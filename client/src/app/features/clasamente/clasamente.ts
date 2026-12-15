import { Component, DestroyRef, Injector, LOCALE_ID, afterNextRender, computed, inject, signal } from '@angular/core';
import { DecimalPipe, formatDate } from '@angular/common';
import { ActivatedRoute } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { ClasamenteService } from '../../core/api/clasamente.service';
import { Liga, RegiuneClasament } from '../../core/models/clasament';
import { mesajEroare } from '../../core/util/erori-api';
import { cuNumar } from '../../core/util/numerale';

interface RandRegiune extends RegiuneClasament {
  pozitie: number;
}

// W05 (raport, Figura 5 și 3.5.8): clasamentul regiunilor și liga nivelului
@Component({
  selector: 'app-clasamente',
  imports: [DecimalPipe, MatButtonModule, MatCardModule, MatProgressBarModule],
  templateUrl: './clasamente.html',
  styleUrl: './clasamente.scss'
})
export class Clasamente {
  private readonly clasamente = inject(ClasamenteService);
  private readonly route = inject(ActivatedRoute);
  private readonly destroyRef = inject(DestroyRef);
  private readonly injector = inject(Injector);
  private readonly locale = inject(LOCALE_ID);

  readonly regiuni = signal<RegiuneClasament[] | null>(null);
  readonly eroareRegiuni = signal('');
  readonly liga = signal<Liga | null>(null);
  readonly eroareLiga = signal('');

  // la scor egal, aceeași poziție (1, 2, 2, 4)
  readonly randuriRegiuni = computed<RandRegiune[]>(() => {
    const ordonate = [...(this.regiuni() ?? [])]
      .sort((a, b) => (b.scor ?? -1) - (a.scor ?? -1) || a.nume.localeCompare(b.nume, 'ro'));
    const randuri: RandRegiune[] = [];
    ordonate.forEach((r, i) => randuri.push({
      ...r,
      pozitie: i > 0 && r.scor === ordonate[i - 1].scor ? randuri[i - 1].pozitie : i + 1
    }));
    return randuri;
  });

  readonly euInPrimii = computed(() => this.liga()?.primii.some(l => l.esteEu) ?? false);

  readonly luna = computed(() => {
    const l = this.liga();
    return l ? formatDate(l.inceputLuna, 'LLLL y', this.locale, 'UTC') : '';
  });

  readonly cuNumar = cuNumar;

  constructor() {
    this.incarcaRegiunile();
    this.incarcaLiga();
  }

  incarcaRegiunile(): void {
    this.eroareRegiuni.set('');
    this.clasamente.regiuni()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: r => this.regiuni.set(r),
        error: e => this.eroareRegiuni.set(mesajEroare(e))
      });
  }

  incarcaLiga(): void {
    this.eroareLiga.set('');
    this.clasamente.liga()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: l => {
          this.liga.set(l);
          // linkul „Vezi poziția” din Containerul meu duce direct la ligă
          if (this.route.snapshot.fragment === 'liga') {
            afterNextRender(
              () => document.getElementById('liga')?.scrollIntoView({ behavior: 'smooth', block: 'start' }),
              { injector: this.injector });
          }
        },
        error: e => this.eroareLiga.set(mesajEroare(e))
      });
  }
}
