import { Component, LOCALE_ID, effect, inject, input, signal } from '@angular/core';
import { formatDate } from '@angular/common';
import { Router } from '@angular/router';
import * as L from 'leaflet';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { ActiuniService } from '../../../core/api/actiuni.service';
import { ActiunePeHarta, FiltreActiuni } from '../../../core/models/actiune';
import { cuNumar, numar } from '../../../core/util/numerale';
import { Harta } from '../../../shared/harta/harta';
import { iconPunct } from '../../../shared/harta/punct';

const ROMANIA = L.latLngBounds([43.6, 20.2], [48.3, 29.8]);
const ZOOM_MAXIM = 14;

@Component({
  selector: 'app-harta-actiuni',
  imports: [MatButtonModule, MatProgressBarModule, Harta],
  templateUrl: './harta-actiuni.html',
  styleUrl: './harta-actiuni.scss'
})
export class HartaActiuni {
  private readonly actiuniService = inject(ActiuniService);
  private readonly router = inject(Router);
  private readonly locale = inject(LOCALE_ID);

  readonly filtre = input.required<FiltreActiuni>();

  readonly zoomMaxim = ZOOM_MAXIM;
  readonly seIncarca = signal(false);
  readonly eroare = signal(false);
  readonly gasite = signal<number | null>(null);
  readonly afisate = signal(0);
  readonly straturi = signal<L.Layer[]>([]);
  readonly limite = signal<L.LatLngBounds>(ROMANIA);

  private readonly incercare = signal(0);

  constructor() {
    effect(onCleanup => {
      const f = this.filtre();
      this.incercare();
      this.seIncarca.set(true);
      this.eroare.set(false);
      const sub = this.actiuniService.harta(f).subscribe({
        next: r => {
          this.afiseaza(r.elemente);
          this.gasite.set(r.total);
          this.seIncarca.set(false);
        },
        error: () => {
          this.eroare.set(true);
          this.seIncarca.set(false);
        }
      });
      onCleanup(() => sub.unsubscribe());
    });
  }

  reincearca(): void {
    this.incercare.update(n => n + 1);
  }

  textGasite(total: number, afisate: number): string {
    const text = cuNumar(total, 'acțiune', 'acțiuni');
    return afisate < total ? `${text}; pe hartă sunt primele ${numar(afisate)}` : text;
  }

  private afiseaza(actiuni: ActiunePeHarta[]): void {
    // acțiunile cu același loc de întâlnire au un singur marcaj, cu toate acțiunile în fereastră
    const grupuri = new Map<string, ActiunePeHarta[]>();
    for (const a of actiuni) {
      const cheie = `${a.lat.toFixed(5)},${a.lng.toFixed(5)}`;
      grupuri.set(cheie, [...(grupuri.get(cheie) ?? []), a]);
    }

    const marcaje = [...grupuri.values()].map(grup =>
      L.marker([grup[0].lat, grup[0].lng], {
        icon: iconPunct(grup.length),
        title: grup.length === 1 ? grup[0].titlu : `${grup.length} acțiuni în același loc`,
        riseOnHover: true
      }).bindPopup(this.popup(grup), { minWidth: 220, maxWidth: 300 }));

    this.afisate.set(actiuni.length);
    this.straturi.set(marcaje);
    this.limite.set(actiuni.length > 0
      ? L.latLngBounds(actiuni.map(a => [a.lat, a.lng] as L.LatLngTuple))
      : ROMANIA);
  }

  private popup(grup: ActiunePeHarta[]): HTMLElement {
    const element = document.createElement('div');
    element.className = 'gl-popup';

    if (grup.length > 1) {
      const titlu = document.createElement('strong');
      titlu.textContent = `${grup.length} acțiuni în același loc`;
      element.appendChild(titlu);
    }

    for (const a of grup) {
      const bloc = document.createElement('div');
      bloc.className = 'gl-popup-actiune';

      const titlu = document.createElement('strong');
      titlu.textContent = a.titlu;
      const data = document.createElement('span');
      data.textContent = `${formatDate(a.inceput, 'EEEE, d MMMM y, HH:mm', this.locale)} – ${formatDate(a.sfarsit, 'HH:mm', this.locale)}`;
      const loc = document.createElement('span');
      loc.textContent = `${a.oras}, ${a.regiune}`;

      const url = this.router.createUrlTree(['/a', a.slug]);
      const link = document.createElement('a');
      link.href = this.router.serializeUrl(url);
      link.textContent = 'Detalii →';
      link.addEventListener('click', e => {
        if (e.button !== 0 || e.ctrlKey || e.metaKey || e.shiftKey) {
          return;
        }
        e.preventDefault();
        this.router.navigateByUrl(url);
      });

      bloc.append(titlu, data, loc, link);
      element.appendChild(bloc);
    }

    return element;
  }
}
