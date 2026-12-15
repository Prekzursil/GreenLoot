import { Component, computed, input } from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { RangCoordonator, ScorCoordonatorScurt } from '../../core/models/actiune';
import { cuNumar } from '../../core/util/numerale';

export const ETICHETE_RANG: Record<RangCoordonator, { scurt: string; lung: string }> = {
  NOU: { scurt: 'Nou', lung: 'Nou' },
  GRADINAR: { scurt: 'Grădinar', lung: 'Grădinar' },
  SILVICULTOR: { scurt: 'Silvicultor', lung: 'Silvicultor' },
  PAZITOR: { scurt: 'Păzitor', lung: 'Păzitor al pădurii' }
};

// rangul și nota medie a coordonatorului (raport, 3.5.9): scurt pe card (W02), complet în detalii (W03)
@Component({
  selector: 'app-insigna-rang',
  imports: [DecimalPipe],
  template: `
    @if (scor(); as s) {
      <span class="insigna" [class.nou]="s.rang === 'NOU'" [attr.title]="titlu()">
        @if (s.rang !== 'NOU') {
          <span aria-hidden="true">★</span>
        }
        {{ varianta() === 'detalii' ? eticheta().lung : eticheta().scurt }}
        @if (varianta() === 'detalii' && s.rang !== 'NOU') {
          · {{ s.scor }}
        }
      </span>
      @if (s.nrNote > 0 && s.notaMedie !== null) {
        <span class="insigna nota" title="Nota medie din evaluările voluntarilor">
          {{ s.notaMedie | number: '1.1-1' }} / 5
          @if (varianta() === 'detalii') {
            ({{ evaluari() }})
          }
        </span>
      }
    }
  `,
  styles: `
    :host {
      display: inline-flex;
      flex-wrap: wrap;
      gap: 6px;
      vertical-align: middle;
    }

    .insigna {
      display: inline-flex;
      align-items: center;
      gap: 4px;
      padding: 1px 10px;
      border: 1px solid var(--gl-culoare-principala);
      border-radius: 12px;
      color: var(--gl-culoare-principala);
      font-size: 0.8rem;
      font-weight: 500;
      line-height: 1.6;
      white-space: nowrap;
    }

    .nou,
    .nota {
      border-color: #bdbdbd;
      color: #555;
    }
  `
})
export class InsignaRang {
  readonly scor = input<ScorCoordonatorScurt | null | undefined>();
  readonly varianta = input<'card' | 'detalii'>('card');

  readonly eticheta = computed(() => ETICHETE_RANG[this.scor()?.rang ?? 'NOU']);

  readonly titlu = computed(() => {
    const s = this.scor();
    if (!s || s.rang === 'NOU') {
      return 'Coordonator nou: are mai puțin de 2 acțiuni validate în ultimele 90 de zile';
    }
    return `Rangul coordonatorului: ${ETICHETE_RANG[s.rang].lung}, scor ${s.scor} din 100`;
  });

  readonly evaluari = computed(() => cuNumar(this.scor()?.nrNote ?? 0, 'evaluare', 'evaluări'));
}
