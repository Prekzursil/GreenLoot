import { Component, DestroyRef, inject, signal } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { PanouCoordonatorService } from '../../../core/api/panou-coordonator.service';
import { ScorCoordonator } from '../../../core/models/panou-coordonator';
import { RangCoordonator } from '../../../core/models/actiune';
import { cuNumar } from '../../../core/util/numerale';
import { ETICHETE_RANG } from '../../../shared/insigna-rang/insigna-rang';

// caseta „Scorul meu de coordonator” din W07 (raport, Figura 7 și 3.5.9)
@Component({
  selector: 'app-scor-coordonator',
  imports: [DecimalPipe, MatButtonModule, MatCardModule, MatProgressBarModule],
  templateUrl: './scor-coordonator.html',
  styleUrl: './scor-coordonator.scss'
})
export class ScorCoordonatorCaseta {
  private readonly panou = inject(PanouCoordonatorService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly scor = signal<ScorCoordonator | null>(null);
  protected readonly eroare = signal(false);

  protected readonly cuNumar = cuNumar;

  constructor() {
    this.reincarca();
  }

  reincarca(): void {
    this.eroare.set(false);
    this.panou.scor()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: s => this.scor.set(s),
        error: () => this.eroare.set(true)
      });
  }

  protected eticheta(rang: RangCoordonator | null): string {
    return rang ? ETICHETE_RANG[rang].lung : '';
  }

  protected procent(valoare: number): number {
    return Math.round(valoare * 100);
  }
}
