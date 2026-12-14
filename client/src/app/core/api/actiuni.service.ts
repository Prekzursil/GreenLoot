import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable, delay, of, throwError } from 'rxjs';
import { ActiuneDetalii, ActiuneSumar, ActiuniPeHarta, FiltreActiuni, Pagina } from '../models/actiune';
import { ACTIUNI_TEST } from './actiuni.mock';

const FOLOSESTE_DATE_TEST = false;

@Injectable({ providedIn: 'root' })
export class ActiuniService {
  private readonly http = inject(HttpClient);

  lista(filtre: FiltreActiuni): Observable<Pagina<ActiuneSumar>> {
    if (FOLOSESTE_DATE_TEST) {
      return of(this.filtreazaLocal(filtre)).pipe(delay(200));
    }

    let params = new HttpParams()
      .set('pagina', filtre.pagina)
      .set('dimensiunePagina', filtre.dimensiunePagina);
    if (filtre.regiuneId) params = params.set('regiuneId', filtre.regiuneId);
    if (filtre.orasId) params = params.set('orasId', filtre.orasId);
    if (filtre.dataDe) params = params.set('dataDe', filtre.dataDe);
    if (filtre.dataPana) params = params.set('dataPana', filtre.dataPana);
    if (filtre.ordonare) params = params.set('ordonare', filtre.ordonare);

    return this.http.get<Pagina<ActiuneSumar>>('/api/actiuni', { params });
  }

  harta(filtre: FiltreActiuni): Observable<ActiuniPeHarta> {
    if (FOLOSESTE_DATE_TEST) {
      const toate = this.filtreazaLocal({ ...filtre, pagina: 1, dimensiunePagina: ACTIUNI_TEST.length });
      const elemente = ACTIUNI_TEST.filter(a => toate.elemente.some(e => e.id === a.id));
      return of({ elemente, total: elemente.length }).pipe(delay(200));
    }

    let params = new HttpParams();
    if (filtre.regiuneId) params = params.set('regiuneId', filtre.regiuneId);
    if (filtre.orasId) params = params.set('orasId', filtre.orasId);
    if (filtre.dataDe) params = params.set('dataDe', filtre.dataDe);
    if (filtre.dataPana) params = params.set('dataPana', filtre.dataPana);

    return this.http.get<ActiuniPeHarta>('/api/harta/actiuni', { params });
  }

  detalii(slug: string): Observable<ActiuneDetalii> {
    if (FOLOSESTE_DATE_TEST) {
      const actiune = ACTIUNI_TEST.find(a => a.slug === slug);
      return actiune ? of(actiune).pipe(delay(200)) : throwError(() => ({ status: 404 }));
    }
    return this.http.get<ActiuneDetalii>(`/api/actiuni/${encodeURIComponent(slug)}`);
  }

  private filtreazaLocal(f: FiltreActiuni): Pagina<ActiuneSumar> {
    const rezultat = ACTIUNI_TEST
      .filter(a => !f.regiuneId || a.regiuneId === f.regiuneId)
      .filter(a => !f.orasId || a.orasId === f.orasId)
      .filter(a => !f.dataDe || a.inceput.slice(0, 10) >= f.dataDe)
      .filter(a => !f.dataPana || a.inceput.slice(0, 10) <= f.dataPana)
      .sort((a, b) => a.inceput.localeCompare(b.inceput));

    const start = (f.pagina - 1) * f.dimensiunePagina;
    return {
      elemente: rezultat.slice(start, start + f.dimensiunePagina),
      total: rezultat.length,
      pagina: f.pagina,
      dimensiunePagina: f.dimensiunePagina
    };
  }
}
