import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { Title } from '@angular/platform-browser';
import { Clipboard } from '@angular/cdk/clipboard';
import { MatCardModule } from '@angular/material/card';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatDividerModule } from '@angular/material/divider';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar, MatSnackBarModule } from '@angular/material/snack-bar';
import { ActiuniService } from '../../../core/api/actiuni.service';
import { ActiuneDetalii } from '../../../core/models/actiune';
import { culoareMaterial } from '../../../core/util/materiale';
import { IstoricNavigare } from '../../../core/util/istoric-navigare';

// W03 – pagina unei acțiuni, deschisă din listă sau din linkul direct /a/{slug} (accesibilă și fără cont)
@Component({
  selector: 'app-detalii-actiune',
  imports: [
    DatePipe, RouterLink,
    MatCardModule, MatButtonModule, MatIconModule, MatDividerModule,
    MatProgressBarModule, MatSnackBarModule
  ],
  templateUrl: './detalii-actiune.html',
  styleUrl: './detalii-actiune.scss'
})
export class DetaliiActiune {
  private readonly actiuniService = inject(ActiuniService);
  private readonly titlu = inject(Title);
  private readonly clipboard = inject(Clipboard);
  private readonly snackBar = inject(MatSnackBar);
  protected readonly istoric = inject(IstoricNavigare);

  // :slug din rută (withComponentInputBinding)
  readonly slug = input.required<string>();

  readonly actiune = signal<ActiuneDetalii | null>(null);
  readonly seIncarca = signal(true);
  readonly negasita = signal(false);
  readonly eroare = signal(false);

  readonly culoareMaterial = culoareMaterial;

  // durata în ore (ex. 4 sau 4,5)
  readonly durataOre = computed(() => {
    const a = this.actiune();
    if (!a) return 0;
    const ore = (new Date(a.sfarsit).getTime() - new Date(a.inceput).getTime()) / 3_600_000;
    return Math.round(ore * 10) / 10;
  });

  // acțiunea a început deja (înscrierile sunt închise)
  readonly aInceput = computed(() => {
    const a = this.actiune();
    return !!a && new Date(a.inceput).getTime() <= Date.now();
  });

  readonly linkHarta = computed(() => {
    const a = this.actiune();
    return a ? `https://www.openstreetmap.org/?mlat=${a.lat}&mlon=${a.lng}#map=16/${a.lat}/${a.lng}` : '';
  });

  constructor() {
    effect(onCleanup => {
      const slug = this.slug();
      this.seIncarca.set(true);
      this.negasita.set(false);
      this.eroare.set(false);

      const sub = this.actiuniService.detalii(slug).subscribe({
        next: a => {
          this.actiune.set(a);
          this.seIncarca.set(false);
          this.titlu.setTitle(`${a.titlu} – GreenLoot`);
        },
        error: (e: { status?: number }) => {
          this.actiune.set(null);
          this.seIncarca.set(false);
          if (e?.status === 404) this.negasita.set(true);
          else this.eroare.set(true);
        }
      });
      onCleanup(() => sub.unsubscribe());
    });
  }

  copiazaLinkul(): void {
    const link = `${window.location.origin}/a/${this.slug()}`;
    const ok = this.clipboard.copy(link);
    this.snackBar.open(ok ? 'Linkul a fost copiat.' : 'Linkul nu a putut fi copiat.', undefined, {
      duration: 2500
    });
  }
}
