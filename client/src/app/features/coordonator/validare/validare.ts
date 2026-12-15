import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar, MatSnackBarModule } from '@angular/material/snack-bar';
import { Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { ValidareService } from '../../../core/api/validare.service';
import { ListaValidare, ValidareRequest } from '../../../core/models/validare';
import { eroriPeCampuri, mesajEroare } from '../../../core/util/erori-api';

interface Rand {
  inscriereId: string;
  nume: string;
  email: string;
  prezent: boolean;
  ore: number | null;
  recunoastere: boolean;
  mesaj: string;
}

interface RandCantitate {
  materialId: number;
  denumire: string;
  kg: number | null;
}

// o zecimala, rotunjit in jos, ca sa nu depaseasca durata (serverul accepta o zecimala)
function oreImplicite(durata: number): number {
  return Math.floor(durata * 10) / 10;
}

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
    MatSnackBarModule
  ],
  templateUrl: './validare.html',
  styleUrl: './validare.scss'
})
export class ValidareActiune implements OnInit {
  private readonly serviciu = inject(ValidareService);
  private readonly router = inject(Router);
  private readonly snackBar = inject(MatSnackBar);

  // vine din ruta /coordonator/validare/:id
  readonly id = input.required<string>();

  protected readonly lista = signal<ListaValidare | null>(null);
  protected readonly randuri = signal<Rand[]>([]);
  protected readonly cantitati = signal<RandCantitate[]>([]);
  protected readonly seIncarca = signal(true);
  protected readonly seTrimite = signal(false);
  protected readonly erori = signal<string[]>([]);

  // adminul se întoarce în tab-ul „Acțiuni nevalidate”, coordonatorul în panoul lui
  protected readonly inapoi = computed(() => (this.lista()?.deAdministrator ? '/admin/moderare' : '/coordonator'));
  protected readonly nrRecunoasteri = computed(() => this.randuri().filter(r => r.prezent && r.recunoastere).length);

  ngOnInit(): void {
    this.serviciu
      .lista(this.id())
      .pipe(finalize(() => this.seIncarca.set(false)))
      .subscribe({
        next: l => {
          this.lista.set(l);
          // la început toți sunt prezenți, cu durata întreagă a acțiunii
          this.randuri.set(
            l.inscrisi.map(i => ({
              inscriereId: i.inscriereId,
              nume: `${i.nume} ${i.prenume}`,
              email: i.email,
              prezent: true,
              ore: oreImplicite(l.durataOre),
              recunoastere: false,
              mesaj: ''
            }))
          );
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

  // un absent nu poate primi recunoaștere
  protected seteazaPrezent(index: number, prezent: boolean): void {
    this.randuri.update(rs =>
      rs.map((r, i) => (i === index ? { ...r, prezent, recunoastere: prezent && r.recunoastere } : r))
    );
  }

  protected seteazaRecunoastere(index: number, recunoastere: boolean): void {
    this.randuri.update(rs => rs.map((r, i) => (i === index ? { ...r, recunoastere } : r)));
  }

  protected seteazaMesaj(index: number, mesaj: string): void {
    this.randuri.update(rs => rs.map((r, i) => (i === index ? { ...r, mesaj } : r)));
  }

  // bifa se blochează după a 3-a recunoaștere (serverul și triggerul verifică din nou)
  protected recunoastereBlocata(r: Rand): boolean {
    const l = this.lista();
    return !r.prezent || (!r.recunoastere && !!l && this.nrRecunoasteri() >= l.maxRecunoasteri);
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
    const probleme: string[] = [];
    for (const r of this.randuri()) {
      if (!r.prezent) continue;
      if (r.ore === null || r.ore <= 0) probleme.push(`${r.nume}: completează orele.`);
      else if (r.ore > l.durataOre) probleme.push(`${r.nume}: orele depășesc durata acțiunii (${l.durataOre} ore).`);
    }
    if (this.nrRecunoasteri() > l.maxRecunoasteri) {
      probleme.push(`Poți acorda cel mult ${l.maxRecunoasteri} recunoașteri.`);
    }
    if (this.cantitati().some(c => c.kg !== null && c.kg < 0)) {
      probleme.push('Cantitățile nu pot fi negative.');
    }
    if (probleme.length > 0) {
      this.erori.set(probleme);
      return;
    }

    if (!confirm('Validezi acțiunea? După validare nu mai poți schimba deciziile.')) return;

    const cerere: ValidareRequest = {
      decizii: this.randuri().map(r => ({
        inscriereId: r.inscriereId,
        prezent: r.prezent,
        ore: r.prezent ? r.ore : null
      })),
      cantitati: this.cantitati()
        .filter(c => c.kg !== null)
        .map(c => ({ materialId: c.materialId, kg: c.kg! })),
      recunoasteri: l.poateRecunoaste
        ? this.randuri()
            .filter(r => r.prezent && r.recunoastere)
            .map(r => ({ inscriereId: r.inscriereId, mesaj: r.mesaj.trim() || null }))
        : []
    };

    this.seTrimite.set(true);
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
  }
}