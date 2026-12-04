import { Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe, PercentPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { RouterLink } from '@angular/router';
import { MatCardModule } from '@angular/material/card';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatButtonModule } from '@angular/material/button';
import { ContainerSgr } from './container-sgr/container-sgr';
import { PROGRES_INITIAL, ProgresVoluntar } from '../../core/models/progres';
import { ProgresService } from '../../core/api/progres.service';

// cheia sub care browserul ține minte câte sticle a văzut voluntarul la ultima vizită
const CHEIE_STICLE_VAZUTE = 'greenloot.sticleVazute.';

@Component({
  selector: 'app-containerul-meu',
  imports: [DatePipe, DecimalPipe, PercentPipe, RouterLink, MatCardModule, MatProgressBarModule, MatButtonModule, ContainerSgr],
  templateUrl: './containerul-meu.html',
  styleUrl: './containerul-meu.scss'
})
export class ContainerulMeu {
  private readonly api = inject(ProgresService);

  readonly progres = signal<ProgresVoluntar>(PROGRES_INITIAL);
  readonly sticleNoi = signal(0);
  readonly stare = signal<'incarcare' | 'gata' | 'eroare'>('incarcare');
  readonly mesajEroare = signal('');

  readonly procent = computed(() => {
    const p = this.progres();
    return Math.round((100 * p.sticleInContainer) / Math.max(1, p.capacitate));
  });

  readonly sticleRamase = computed(() => {
    const p = this.progres();
    return Math.max(0, p.capacitate - p.sticleInContainer);
  });

  // XP-ul care mai lipsește până la nivelul următor (null la nivelul maxim)
  readonly xpLipsa = computed(() => {
    const p = this.progres();
    return p.xpNivelUrmator == null ? null : Math.max(0, p.xpNivelUrmator - p.xp);
  });

  readonly etape = [
    { cod: 'umplere', text: 'se umple' },
    { cod: 'crapa', text: 'geamul crapă' },
    { cod: 'perdea', text: 'perdeaua' },
    { cod: 'tub', text: 'BOING! tubul se golește' },
    { cod: 'gol', text: 'gol, de la capăt' }
  ];

  constructor() {
    this.api.progres().subscribe({
      next: p => {
        this.sticleNoi.set(this.sticleDeLaUltimaVizita(p));
        this.progres.set(p);
        this.stare.set('gata');
      },
      error: (e: HttpErrorResponse) => {
        this.stare.set('eroare');
        this.mesajEroare.set(
          e.status === 401 ? 'Autentifică-te ca voluntar ca să-ți vezi containerul.'
            : e.status === 403 ? 'Containerul SGR este doar pentru voluntari.'
              : 'Nu am putut încărca progresul. Încearcă din nou peste câteva momente.');
      }
    });
  }

  // Sticlele primite de la ultima vizită cad animat; restul sunt deja în container.
  // La prima vizită cad sticlele de la ultima participare validată.
  private sticleDeLaUltimaVizita(p: ProgresVoluntar): number {
    try {
      const cheie = CHEIE_STICLE_VAZUTE + p.nume;
      const vazute = localStorage.getItem(cheie);
      localStorage.setItem(cheie, String(p.sticleTotal));
      const noi = vazute === null
        ? (p.ultimeleSticle[0]?.sticle ?? 0)
        : p.sticleTotal - Number(vazute);
      return Math.max(0, Math.min(noi, p.sticleInContainer));
    } catch {
      // browserul nu permite stocarea (de ex. mod privat): fără animație
      return 0;
    }
  }
}
