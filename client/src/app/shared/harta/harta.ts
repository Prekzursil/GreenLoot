import {
  Component, DestroyRef, ElementRef, ViewEncapsulation,
  afterNextRender, effect, inject, input, signal, viewChild
} from '@angular/core';
import * as L from 'leaflet';

// 'simplu': fără fundal de hartă (merge și fără internet); 'osm': fundal OpenStreetMap
export type FundalHarta = 'simplu' | 'osm';

const CENTRU_ROMANIA: L.LatLngTuple = [45.9, 24.97];
const MARGINE: L.PointTuple = [12, 12];
// sub această lățime (telefon), marcajele și etichetele se micșorează
const LATIME_INGUSTA = 560;

@Component({
  selector: 'app-harta',
  template: `<div #container class="gl-harta" [class.gl-harta-simplu]="fundal() === 'simplu'"
                  role="region" [attr.aria-label]="eticheta()"></div>`,
  styleUrl: './harta.scss',
  encapsulation: ViewEncapsulation.None,
  host: { class: 'gl-harta-gazda' }
})
export class Harta {
  readonly fundal = input<FundalHarta>('osm');
  readonly straturi = input<readonly L.Layer[]>([]);
  readonly limite = input<L.LatLngBounds | null>(null);
  // la redimensionare harta se reîncadrează pe limite (de ex. când se rotește telefonul)
  readonly incadrareFixa = input(false);
  // la încadrare, harta nu se apropie mai mult de atât (de ex. când e un singur punct)
  readonly zoomMaxim = input<number | undefined>(undefined);
  readonly eticheta = input('Hartă');

  private readonly container = viewChild.required<ElementRef<HTMLDivElement>>('container');
  private readonly harta = signal<L.Map | null>(null);
  private readonly afisate = new Set<L.Layer>();
  private observator?: ResizeObserver;
  private cadru = 0;

  constructor() {
    afterNextRender(() => this.creeaza());

    effect(() => {
      const harta = this.harta();
      const straturi = this.straturi();
      if (!harta) {
        return;
      }
      const noi = new Set(straturi);
      for (const strat of [...this.afisate]) {
        if (!noi.has(strat)) {
          harta.removeLayer(strat);
          this.afisate.delete(strat);
        }
      }
      for (const strat of straturi) {
        if (!this.afisate.has(strat)) {
          strat.addTo(harta);
          this.afisate.add(strat);
        }
      }
    });

    effect(() => {
      const harta = this.harta();
      const limite = this.limite();
      if (!harta || !limite?.isValid()) {
        return;
      }
      harta.fitBounds(limite, { padding: MARGINE, maxZoom: this.zoomMaxim() });
      if (this.fundal() === 'simplu') {
        harta.setMaxBounds(limite.pad(0.3));
      }
    });

    inject(DestroyRef).onDestroy(() => {
      cancelAnimationFrame(this.cadru);
      this.observator?.disconnect();
      this.harta()?.remove();
    });
  }

  private creeaza(): void {
    const element = this.container().nativeElement;
    const simplu = this.fundal() === 'simplu';

    const harta = L.map(element, {
      center: CENTRU_ROMANIA,
      zoom: 6,
      zoomSnap: simplu ? 0.25 : 1,
      scrollWheelZoom: false,
      // pe telefon, harta simplă nu prinde degetul, ca pagina să se poată derula peste ea
      dragging: !(simplu && L.Browser.mobile),
      attributionControl: !simplu
    });

    if (!simplu) {
      L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
        maxZoom: 19,
        attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>'
      }).addTo(harta);
    }

    // rotița mouse-ului mărește harta doar după un click pe ea, ca să nu blocheze derularea paginii
    harta.on('click focus', () => harta.scrollWheelZoom.enable());
    harta.on('mouseout blur', () => harta.scrollWheelZoom.disable());

    const marcheazaLatimea = () => element.classList.toggle('gl-harta-ingusta', element.clientWidth < LATIME_INGUSTA);
    marcheazaLatimea();

    this.observator = new ResizeObserver(() => {
      cancelAnimationFrame(this.cadru);
      this.cadru = requestAnimationFrame(() => {
        marcheazaLatimea();
        harta.invalidateSize();
        const limite = this.limite();
        if (this.incadrareFixa() && limite?.isValid()) {
          harta.fitBounds(limite, { padding: MARGINE, maxZoom: this.zoomMaxim() });
        }
      });
    });
    this.observator.observe(element);

    this.harta.set(harta);
  }
}
