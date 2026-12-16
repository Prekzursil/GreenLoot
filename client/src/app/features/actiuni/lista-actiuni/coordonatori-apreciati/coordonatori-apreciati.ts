import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatCardModule } from '@angular/material/card';
import { CoordonatoriApreciatiService } from '../../../../core/api/coordonatori-apreciati.service';
import { ScorCoordonatorScurt } from '../../../../core/models/actiune';
import { CoordonatorApreciat } from '../../../../core/models/coordonator-apreciat';
import { InsignaRang } from '../../../../shared/insigna-rang/insigna-rang';

// secțiunea „Coordonatori apreciați în regiunea ta” de pe pagina principală (W02): primii trei coordonatori
// cu rangul Silvicultor sau Păzitor al pădurii din regiunea voluntarului. Nu apare nimic când lista e goală
// (voluntarul nu are oraș în cont sau în regiunea lui nu e niciunul apreciat) sau când cererea a eșuat:
// e o secțiune informativă și nu poate împiedica pagina.
@Component({
  selector: 'app-coordonatori-apreciati',
  imports: [MatCardModule, InsignaRang],
  templateUrl: './coordonatori-apreciati.html',
  styleUrl: './coordonatori-apreciati.scss'
})
export class CoordonatoriApreciati {
  private readonly api = inject(CoordonatoriApreciatiService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly lista = signal<CoordonatorApreciat[]>([]);

  constructor() {
    // o autentificare sau o deconectare cât pagina e deschisă distruge secțiunea: cererea se oprește odată cu ea
    this.api.apreciati().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: lista => this.lista.set(lista),
      error: () => this.lista.set([])
    });
  }

  // insigna de rang primește scorul scurt, ca pe cardul unei acțiuni
  protected insigna(c: CoordonatorApreciat): ScorCoordonatorScurt {
    return { rang: c.rang, scor: c.scor, notaMedie: null, nrNote: 0 };
  }
}
