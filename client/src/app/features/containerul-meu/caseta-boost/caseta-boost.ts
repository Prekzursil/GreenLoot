import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { MatCardModule } from '@angular/material/card';
import { RouterLink } from '@angular/router';
import { IstoricService } from '../../../core/api/istoric.service';
import { Boost } from '../../../core/models/istoric';

// boost-ul primit de la un coordonator (CF-C12); nu apare nimic dacă nu există unul disponibil
@Component({
  selector: 'app-caseta-boost',
  imports: [DatePipe, RouterLink, MatCardModule],
  template: `
    @if (urmatorul(); as b) {
      <mat-card appearance="outlined" class="boost">
        <mat-card-content>
          <span class="simbol" aria-hidden="true">⚡</span>
          <div>
            <h2>Boost +{{ b.procent }}% XP</h2>
            <p>
              Se aplică automat la următoarea ta participare validată: primești în plus {{ b.procent }}% din XP-ul
              de bază, dacă acțiunea începe până pe {{ b.expiraLa | date: 'd MMMM y' }}.
            </p>
            <p class="mic">
              Primit pentru <a [routerLink]="['/a', b.slug]">{{ b.actiune }}</a>
              @if (b.mesaj) {
                · „{{ b.mesaj }}”
              }
            </p>
            @if (boosturi().length === 2) {
              <p class="mic">Mai ai încă un boost, care se folosește după acesta.</p>
            } @else if (boosturi().length > 2) {
              <p class="mic">
                Mai ai încă {{ boosturi().length - 1 }} boost-uri, folosite pe rând, începând cu cel primit primul.
              </p>
            }
          </div>
        </mat-card-content>
      </mat-card>
    }
  `,
  styles: `
    .boost {
      border-color: #f9a825;
      background: #fffbea;
    }

    mat-card-content {
      display: flex;
      gap: 12px;
      align-items: flex-start;
    }

    .simbol {
      font-size: 1.6rem;
      line-height: 1;
    }

    h2 {
      margin: 0 0 4px;
      font-size: 1rem;
    }

    p {
      margin: 0 0 4px;
    }

    .mic {
      font-size: 0.85rem;
      color: #555;
    }

    a {
      color: var(--gl-culoare-principala);
    }
  `
})
export class CasetaBoost {
  protected readonly boosturi = signal<Boost[]>([]);
  protected readonly urmatorul = computed(() => this.boosturi()[0] ?? null);

  constructor() {
    // caseta e informativă: dacă cererea eșuează, pagina rămâne ca înainte
    inject(IstoricService).boost().subscribe({
      next: b => this.boosturi.set(b),
      error: () => this.boosturi.set([])
    });
  }
}
