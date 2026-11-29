import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatSnackBar, MatSnackBarModule } from '@angular/material/snack-bar';
import { MatTabsModule } from '@angular/material/tabs';
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { InscrieriService } from '../../core/api/inscrieri.service';
import { InscriereMea, InscrieriMele } from '../../core/models/inscriere';
import { mesajEroare } from '../../core/util/erori-api';
import { mesajConfirmareRetragere } from '../../core/util/retragere';

// W06 – acțiunile voluntarului
@Component({
  selector: 'app-actiunile-mele',
  imports: [
    DatePipe,
    NgTemplateOutlet,
    RouterLink,
    MatButtonModule,
    MatCardModule,
    MatSnackBarModule,
    MatTabsModule
  ],
  templateUrl: './actiunile-mele.html',
  styleUrl: './actiunile-mele.scss'
})
export class ActiunileMele implements OnInit {
  private readonly inscrieri = inject(InscrieriService);
  private readonly snackBar = inject(MatSnackBar);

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

  protected retrage(i: InscriereMea): void {
    if (this.seRetrage() || !confirm(mesajConfirmareRetragere(i.inceput))) return;

    this.seRetrage.set(i.id);
    this.inscrieri
      .retrage(i.id)
      .pipe(finalize(() => this.seRetrage.set(null)))
      .subscribe({
        next: () => {
          this.snackBar.open('Te-ai retras de la acțiune.', 'OK', { duration: 4000 });
          this.incarca();
        },
        error: (e: HttpErrorResponse) =>
          this.snackBar.open(mesajEroare(e), 'OK', { duration: 6000 })
      });
  }

  protected eticheta(i: InscriereMea): string {
    if (i.statusActiune === 'ANULATA') return 'Acțiune anulată';
    if (i.status === 'INSCRIS' && ['DESFASURATA', 'NEVALIDATA'].includes(i.statusActiune)) {
      return 'În așteptarea validării';
    }
    switch (i.status) {
      case 'INSCRIS':
        return 'Înscris';
      case 'PREZENT_NEVALIDAT':
        return 'Prezent, în așteptarea validării';
      case 'VALIDAT':
        return 'Validat';
      case 'ABSENT':
        return 'Absent';
      case 'ANULAT':
        return 'Anulat';
      default:
        return i.status;
    }
  }
}