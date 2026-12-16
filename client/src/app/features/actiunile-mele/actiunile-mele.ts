import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatSnackBar, MatSnackBarModule } from '@angular/material/snack-bar';
import { MatTabsModule } from '@angular/material/tabs';
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { InscrieriService } from '../../core/api/inscrieri.service';
import { InscriereMea, InscrieriMele } from '../../core/models/inscriere';
import { mesajEroare } from '../../core/util/erori-api';
import { mesajConfirmareRetragere, mesajRetragere } from '../../core/util/retragere';
import { DateEvaluare, EvaluareDialog, RezultatEvaluare } from './evaluare-dialog';
import { cereConfirmare } from '../../shared/confirmare-dialog/confirmare-dialog';

@Component({
  selector: 'app-actiunile-mele',
  imports: [
    DatePipe,
    NgTemplateOutlet,
    RouterLink,
    MatButtonModule,
    MatCardModule,
    MatIconModule,
    MatSnackBarModule,
    MatTabsModule
  ],
  templateUrl: './actiunile-mele.html',
  styleUrl: './actiunile-mele.scss'
})
export class ActiunileMele implements OnInit {
  private readonly inscrieri = inject(InscrieriService);
  private readonly snackBar = inject(MatSnackBar);
  private readonly dialog = inject(MatDialog);

  protected readonly stele = [1, 2, 3, 4, 5];

  protected readonly date = signal<InscrieriMele | null>(null);
  protected readonly seIncarca = signal(true);
  protected readonly eroare = signal<string | null>(null);
  protected readonly seRetrage = signal<string | null>(null);

  ngOnInit(): void {
    this.incarca();
  }

  protected incarca(): void {
    this.eroare.set(null);
    this.inscrieri
      .actiunileMele()
      .pipe(finalize(() => this.seIncarca.set(false)))
      .subscribe({
        next: (d) => this.date.set(d),
        error: (e: HttpErrorResponse) => this.eroare.set(mesajEroare(e))
      });
  }

  protected poateRetrage(i: InscriereMea): boolean {
    return (
      i.status === 'INSCRIS' &&
      i.statusActiune === 'APROBATA' &&
      new Date(i.inceput).getTime() > Date.now()
    );
  }

  protected evalueaza(i: InscriereMea): void {
    this.dialog
      .open<EvaluareDialog, DateEvaluare, RezultatEvaluare>(EvaluareDialog, {
        data: { actiuneId: i.id, titlu: i.titlu },
        width: '520px',
        maxWidth: '95vw',
        autoFocus: 'first-tabbable'
      })
      .afterClosed()
      .subscribe(rezultat => {
        if (rezultat === 'reincarca') {
          this.incarca();
        } else if (rezultat) {
          this.date.update(d => d && {
            ...d,
            incheiate: d.incheiate.map(x =>
              x.id === i.id ? { ...x, notaMea: rezultat.nota, poateEvalua: false, evaluarePanaLa: null } : x)
          });
          const mesaj = rezultat.xp > 0
            ? `Mulțumim pentru evaluare! Ai primit ${rezultat.xp} XP.`
            : 'Mulțumim pentru evaluare!';
          this.snackBar.open(mesaj, 'OK', { duration: 5000 });
        }
      });
  }

  protected retrage(i: InscriereMea): void {
    if (this.seRetrage()) return;

    // retragerea e ireversibilă: confirmarea într-un dialog, nu în confirm() al browserului.
    // Butonul rămâne blocat cât timp dialogul e deschis.
    this.seRetrage.set(i.id);
    cereConfirmare(this.dialog, {
      titlu: 'Retrage-te din acțiune',
      subiect: i.titlu,
      mesaj: mesajConfirmareRetragere(i.inceput),
      etichetaConfirmare: 'Retrage-te'
    }).subscribe(confirma => {
      if (!confirma) {
        this.seRetrage.set(null);
        return;
      }

      this.inscrieri
        .retrage(i.id)
        .pipe(finalize(() => this.seRetrage.set(null)))
        .subscribe({
          next: r => {
            // mesajul unei retrageri târzie e mai lung, deci stă mai mult pe ecran
            this.snackBar.open(mesajRetragere(r.retragereTarzie), 'OK', {
              duration: r.retragereTarzie ? 9000 : 4000
            });
            this.incarca();
          },
          error: (e: HttpErrorResponse) =>
            this.snackBar.open(mesajEroare(e), 'OK', { duration: 6000 })
        });
    });
  }
}