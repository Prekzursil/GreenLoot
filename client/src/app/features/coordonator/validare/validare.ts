import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatDialog } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatRadioModule } from '@angular/material/radio';
import { MatSnackBar, MatSnackBarModule } from '@angular/material/snack-bar';
import { Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { ValidareService } from '../../../core/api/validare.service';
import { ListaValidare } from '../../../core/models/validare';
import { eroriPeCampuri, mesajEroare } from '../../../core/util/erori-api';
import { cereConfirmare } from '../../../shared/confirmare-dialog/confirmare-dialog';
import {
  RandCantitate,
  RandValidare,
  cerereValidare,
  esteRecunoastereBlocata,
  numarRecunoasteri,
  oreImplicite,
  problemeValidare,
  randuriPentruValidare
} from './validare-logica';

@Component({
  selector: 'app-validare-actiune',
  imports: [
    DatePipe,
    RouterLink,
    MatButtonModule,
    MatCheckboxModule,
    MatFormFieldModule,
    MatInputModule,
    MatProgressBarModule,
    MatRadioModule,
    MatSnackBarModule
  ],
  templateUrl: './validare.html',
  styleUrl: './validare.scss'
})
export class ValidareActiune implements OnInit {
  private readonly serviciu = inject(ValidareService);
  private readonly router = inject(Router);
  private readonly snackBar = inject(MatSnackBar);
  private readonly dialog = inject(MatDialog);

  // vine din ruta /coordonator/validare/:id
  readonly id = input.required<string>();

  protected readonly lista = signal<ListaValidare | null>(null);
  protected readonly randuri = signal<RandValidare[]>([]);
  protected readonly cantitati = signal<RandCantitate[]>([]);
  protected readonly seIncarca = signal(true);
  protected readonly seTrimite = signal(false);
  protected readonly erori = signal<string[]>([]);
  // după o încercare de validare, rândurile rămase fără decizie se evidențiază
  protected readonly arataNedecise = signal(false);

  // adminul se întoarce în tab-ul „Acțiuni nevalidate”, coordonatorul în panoul lui
  protected readonly inapoi = computed(() => (this.lista()?.deAdministrator ? '/admin/moderare' : '/coordonator'));
  protected readonly nrRecunoasteri = computed(() => numarRecunoasteri(this.randuri()));

  ngOnInit(): void {
    this.serviciu
      .lista(this.id())
      .pipe(finalize(() => this.seIncarca.set(false)))
      .subscribe({
        next: l => {
          this.lista.set(l);
          // la început nimeni nu e nici prezent, nici absent: decizia se ia explicit pe fiecare rând
          this.randuri.set(randuriPentruValidare(l));
          this.cantitati.set(l.materiale.map(m => ({ materialId: m.id, denumire: m.denumire, kg: null })));
        },
        error: e => this.erori.set([mesajEroare(e)])
      });
  }

  protected toatiPrezenti(): void {
    const d = this.lista()?.durataOre;
    const durata = d == null ? null : oreImplicite(d);
    this.randuri.update(rs => rs.map(r => ({ ...r, prezent: true, ore: r.ore ?? durata })));
  }

  // decizia explicită: „Prezent” sau „Absent”; la „Prezent”, orele pornesc de la durata acțiunii.
  // un absent nu poate primi recunoaștere
  protected seteazaPrezent(index: number, prezent: boolean): void {
    const durata = oreImplicite(this.lista()?.durataOre ?? 0);
    this.randuri.update(rs =>
      rs.map((r, i) =>
        i === index
          ? {
              ...r,
              prezent,
              ore: prezent ? (r.ore ?? durata) : r.ore,
              recunoastere: prezent && r.recunoastere
            }
          : r
      )
    );
  }

  protected seteazaRecunoastere(index: number, recunoastere: boolean): void {
    this.randuri.update(rs => rs.map((r, i) => (i === index ? { ...r, recunoastere } : r)));
  }

  protected seteazaMesaj(index: number, mesaj: string): void {
    this.randuri.update(rs => rs.map((r, i) => (i === index ? { ...r, mesaj } : r)));
  }

  // bifa se blochează la un rând fără decizie, la absent și după a 3-a recunoaștere
  // (serverul și triggerul verifică din nou)
  protected recunoastereBlocata(r: RandValidare): boolean {
    const l = this.lista();
    return !!l && esteRecunoastereBlocata(r, l, this.randuri());
  }

  protected seteazaOre(index: number, valoare: string): void {
    const ore = valoare === '' ? null : Number(valoare);
    this.randuri.update(rs => rs.map((r, i) => (i === index ? { ...r, ore } : r)));
  }

  protected seteazaKg(index: number, valoare: string): void {
    const kg = valoare === '' ? null : Number(valoare);
    this.cantitati.update(cs => cs.map((c, i) => (i === index ? { ...c, kg } : c)));
  }

  protected valideaza(): void {
    const l = this.lista();
    if (!l) return;

    // verificările simple le fac și aici, restul le face serverul
    const probleme = problemeValidare(this.randuri(), l, this.cantitati());
    if (probleme.length > 0) {
      this.arataNedecise.set(this.randuri().some(r => r.prezent === null));
      this.erori.set(probleme);
      return;
    }

    // publicarea e ireversibilă: confirmarea într-un dialog, nu în confirm() al browserului.
    // Butonul rămâne blocat cât timp dialogul e deschis.
    this.seTrimite.set(true);
    cereConfirmare(this.dialog, {
      titlu: 'Validează și publică',
      subiect: l.titlu,
      mesaj: 'După validare nu mai poți schimba deciziile.',
      etichetaConfirmare: 'Validează'
    }).subscribe(confirma => {
      if (!confirma) {
        this.seTrimite.set(false);
        return;
      }

      const cerere = cerereValidare(this.randuri(), l, this.cantitati());
      this.erori.set([]);
      this.serviciu.valideaza(this.id(), cerere).subscribe({
        next: r => {
          const boost = r.recunoasteri > 0 ? ` Recunoașteri acordate: ${r.recunoasteri}.` : '';
          this.snackBar.open(`Acțiunea a fost validată.${boost}`, 'OK', { duration: 5000 });
          this.router.navigateByUrl(this.inapoi());
        },
        error: (e: HttpErrorResponse) => {
          this.seTrimite.set(false);
          const deLaServer = Object.values(eroriPeCampuri(e)).flat();
          this.erori.set(deLaServer.length > 0 ? deLaServer : [mesajEroare(e)]);
        }
      });
    });
  }
}