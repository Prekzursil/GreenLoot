import { Component, DestroyRef, ElementRef, computed, inject, signal, viewChild } from '@angular/core';
import { Router } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { forkJoin } from 'rxjs';
import * as L from 'leaflet';
import type { Feature, MultiPolygon, Polygon } from 'geojson';
import { MatCardModule } from '@angular/material/card';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { ClasamenteService } from '../../core/api/clasamente.service';
import { ContururiRegiuni, ProprietatiContur, RegiuneClasament } from '../../core/models/clasament';
import { mesajEroare } from '../../core/util/erori-api';
import { cuNumar, numar } from '../../core/util/numerale';
import { Harta } from '../../shared/harta/harta';
import { CULORI_BUTOI, iconButoi, iconInCurand, nivelButoi, procentLimitat, textProcent } from '../../shared/harta/butoi';

type Contur = Feature<Polygon | MultiPolygon, ProprietatiContur>;

const STIL_ACOPERITA: L.PathOptions = { color: '#5b7f5b', weight: 1.2, fillColor: '#d6ead6', fillOpacity: 1 };
const STIL_ACTIVA: L.PathOptions = { ...STIL_ACOPERITA, weight: 2.5, fillColor: '#c6e2c6' };
const STIL_IN_CURAND: L.PathOptions = { color: '#c4c4c4', weight: 1, fillColor: '#ececec', fillOpacity: 1 };

// „Sudul Transilvaniei” și „sudul transilvaniei ” sunt aceeași regiune
const cheie = (nume: string) => nume.normalize('NFD').replace(/[̀-ͯ]/g, '').trim().toLowerCase();

@Component({
  selector: 'app-harta-regiuni',
  imports: [MatCardModule, MatButtonModule, MatProgressBarModule, Harta],
  templateUrl: './harta-regiuni.html',
  styleUrl: './harta-regiuni.scss'
})
export class HartaRegiuni {
  private readonly clasamente = inject(ClasamenteService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly zonaHarta = viewChild<ElementRef<HTMLElement>>('zonaHarta');

  readonly stare = signal<'incarcare' | 'gata' | 'eroare'>('incarcare');
  readonly mesaj = signal('');
  readonly regiuni = signal<RegiuneClasament[]>([]);
  readonly straturi = signal<L.Layer[]>([]);
  readonly limite = signal<L.LatLngBounds | null>(null);
  readonly cuButoi = signal<ReadonlySet<number>>(new Set());
  readonly areRegiuniInCurand = signal(false);

  private readonly butoaie = new Map<number, L.Marker>();

  readonly culori = CULORI_BUTOI;
  readonly textProcent = textProcent;

  readonly ordonate = computed(() =>
    [...this.regiuni()].sort((a, b) =>
      (b.procent ?? -1) - (a.procent ?? -1) || a.nume.localeCompare(b.nume, 'ro')));

  readonly areFaraObiectiv = computed(() => this.regiuni().some(r => r.procent === null));

  constructor() {
    this.incarca();
  }

  incarca(): void {
    this.stare.set('incarcare');
    forkJoin([this.clasamente.regiuni(), this.clasamente.contururi()])
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: ([regiuni, contururi]) => {
          this.construieste(regiuni, contururi);
          this.stare.set('gata');
        },
        error: e => {
          this.mesaj.set(mesajEroare(e));
          this.stare.set('eroare');
        }
      });
  }

  deschide(regiuneId: number): void {
    const butoi = this.butoaie.get(regiuneId);
    if (!butoi) {
      return;
    }
    butoi.openPopup();
    if (matchMedia('(max-width: 900px)').matches) {
      this.zonaHarta()?.nativeElement.scrollIntoView({ behavior: 'smooth', block: 'center' });
    }
  }

  culoare(r: RegiuneClasament): string {
    return CULORI_BUTOI[nivelButoi(r.procent)];
  }

  latime(r: RegiuneClasament): number {
    return procentLimitat(r.procent);
  }

  private construieste(regiuni: RegiuneClasament[], contururi: ContururiRegiuni): void {
    const dupaId = new Map(regiuni.map(r => [r.regiuneId, r]));
    const dupaNume = new Map(regiuni.map(r => [cheie(r.nume), r]));

    // poligoanele „În curând” se desenează primele, ca marginile regiunilor acoperite să rămână deasupra
    const inCurand: L.Layer[] = [];
    const acoperite: L.Layer[] = [];
    const etichete: L.Layer[] = [];
    this.butoaie.clear();

    for (const contur of contururi.features as Contur[]) {
      const p = contur.properties;
      // după id; o regiune adăugată ulterior în baza de date se recunoaște și după nume
      const regiune = (p.regiuneId !== null ? dupaId.get(p.regiuneId) : undefined)
        ?? (p.nume ? dupaNume.get(cheie(p.nume)) : undefined);

      if (!regiune || this.butoaie.has(regiune.regiuneId)) {
        inCurand.push(L.geoJSON(contur, { style: STIL_IN_CURAND, interactive: false }));
        if (p.nume) {
          etichete.push(L.marker(p.centru, { icon: iconInCurand(p.nume), interactive: false, keyboard: false }));
        }
        continue;
      }

      const poligon = L.geoJSON(contur, { style: STIL_ACOPERITA });
      poligon.on('click', () => this.deschide(regiune.regiuneId));
      poligon.on('mouseover', () => poligon.setStyle(STIL_ACTIVA));
      poligon.on('mouseout', () => poligon.setStyle(STIL_ACOPERITA));
      acoperite.push(poligon);

      const butoi = L.marker(p.centru, {
        icon: iconButoi(regiune.regiuneId, regiune.nume, regiune.procent),
        title: regiune.procent === null
          ? `${regiune.nume}: fără obiectiv anual`
          : `${regiune.nume}: ${textProcent(regiune.procent)} curățat`,
        riseOnHover: true
      }).bindPopup(this.popup(regiune), { minWidth: 200, maxWidth: 280 });
      this.butoaie.set(regiune.regiuneId, butoi);
    }

    this.regiuni.set(regiuni);
    this.cuButoi.set(new Set(this.butoaie.keys()));
    this.areRegiuniInCurand.set(etichete.length > 0);
    this.straturi.set([...inCurand, ...acoperite, ...etichete, ...this.butoaie.values()]);
    this.limite.set(L.geoJSON(contururi).getBounds());
  }

  private popup(r: RegiuneClasament): HTMLElement {
    const element = document.createElement('div');
    element.className = 'gl-popup';

    const titlu = document.createElement('strong');
    titlu.textContent = r.procent === null ? r.nume : `${r.nume} · ${textProcent(r.procent)}`;
    if (r.esteRegiuneaMea) {
      const aTa = document.createElement('span');
      aTa.className = 'gl-a-ta';
      aTa.textContent = 'regiunea ta';
      titlu.appendChild(aTa);
    }
    element.appendChild(titlu);

    const linie = (text: string) => {
      const span = document.createElement('span');
      span.textContent = text;
      element.appendChild(span);
    };
    linie(r.obiectivKgAnual === null
      ? `${numar(r.kg12Luni)} kg validate; obiectivul anual nu a fost stabilit încă`
      : `${numar(r.kg12Luni)} kg validate din obiectivul de ${numar(r.obiectivKgAnual)} kg`);
    linie(r.actiuni12Luni === 0
      ? 'Nicio acțiune validată în ultimele 12 luni'
      : `${cuNumar(r.actiuni12Luni, 'acțiune validată', 'acțiuni validate')} · ${cuNumar(r.voluntari12Luni, 'voluntar', 'voluntari')}`);

    const url = this.router.createUrlTree(['/'], { queryParams: { regiune: r.regiuneId } });
    const link = document.createElement('a');
    link.href = this.router.serializeUrl(url);
    link.textContent = 'Vezi acțiunile din regiune →';
    link.addEventListener('click', e => {
      // Ctrl / Cmd / Shift + click deschide linkul într-un tab nou, ca orice link
      if (e.button !== 0 || e.ctrlKey || e.metaKey || e.shiftKey) {
        return;
      }
      e.preventDefault();
      this.router.navigateByUrl(url);
    });
    element.appendChild(link);

    return element;
  }
}
