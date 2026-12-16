import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { RouterLink } from '@angular/router';
import { IstoricService } from '../../core/api/istoric.service';
import { Istoric as DateIstoric, ParticipareIstoric } from '../../core/models/istoric';
import { mesajEroare } from '../../core/util/erori-api';
import { mesajEroareExport, numeFisierExportIstoric, salveazaFisier } from './export-csv';

@Component({
  selector: 'app-istoric',
  imports: [DatePipe, DecimalPipe, RouterLink, MatButtonModule, MatCardModule, MatIconModule, MatProgressBarModule],
  templateUrl: './istoric.html',
  styleUrl: './istoric.scss'
})
export class Istoric implements OnInit {
  private readonly api = inject(IstoricService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly date = signal<DateIstoric | null>(null);
  protected readonly eroare = signal<string | null>(null);
  protected readonly stele = [1, 2, 3, 4, 5];

  protected readonly seExporta = signal(false);
  protected readonly eroareExport = signal<string | null>(null);

  ngOnInit(): void {
    this.incarca();
  }

  protected incarca(): void {
    this.eroare.set(null);
    this.date.set(null);
    this.api.istoric().subscribe({
      next: d => this.date.set(d),
      error: (e: HttpErrorResponse) => this.eroare.set(mesajEroare(e))
    });
  }

  // exportul CSV (CF-V17): fișierul vine de la server cu cererea autentificată și se salvează prin browser;
  // dacă utilizatorul pleacă dintre pagini cât se așteaptă, descărcarea nu mai pornește
  protected exporta(): void {
    if (this.seExporta()) {
      return;
    }

    this.seExporta.set(true);
    this.eroareExport.set(null);
    this.api.exportCsv().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: blob => {
        salveazaFisier(blob, numeFisierExportIstoric(new Date()));
        this.seExporta.set(false);
      },
      error: async (e: unknown) => {
        this.eroareExport.set(await mesajEroareExport(e));
        this.seExporta.set(false);
      }
    });
  }

  // „Participare 77 · Explorator 15 · Evaluare 5”
  protected detalii(p: ParticipareIstoric): string {
    return p.detalii.map(d => `${d.eticheta} ${d.xp > 0 ? '' : '−'}${Math.abs(d.xp)}`).join(' · ');
  }
}
