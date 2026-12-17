import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { ActiuneDetalii, ActiuneSumar, ActiuniPeHarta, FiltreActiuni, Pagina } from '../models/actiune';

@Injectable({ providedIn: 'root' })
export class ActiuniService {
  private readonly http = inject(HttpClient);

  lista(filtre: FiltreActiuni): Observable<Pagina<ActiuneSumar>> {
    let params = new HttpParams()
      .set('pagina', filtre.pagina)
      .set('dimensiunePagina', filtre.dimensiunePagina);
    if (filtre.regiuneId) params = params.set('regiuneId', filtre.regiuneId);
    if (filtre.orasId) params = params.set('orasId', filtre.orasId);
    if (filtre.dataDe) params = params.set('dataDe', filtre.dataDe);
    if (filtre.dataPana) params = params.set('dataPana', filtre.dataPana);
    if (filtre.material) params = params.set('material', filtre.material);
    if (filtre.doarLocuriLibere) params = params.set('doarLocuriLibere', true);
    if (filtre.ordonare) params = params.set('ordonare', filtre.ordonare);

    return this.http.get<Pagina<ActiuneSumar>>('/api/actiuni', { params });
  }

  harta(filtre: FiltreActiuni): Observable<ActiuniPeHarta> {
    let params = new HttpParams();
    if (filtre.regiuneId) params = params.set('regiuneId', filtre.regiuneId);
    if (filtre.orasId) params = params.set('orasId', filtre.orasId);
    if (filtre.dataDe) params = params.set('dataDe', filtre.dataDe);
    if (filtre.dataPana) params = params.set('dataPana', filtre.dataPana);
    if (filtre.material) params = params.set('material', filtre.material);
    if (filtre.doarLocuriLibere) params = params.set('doarLocuriLibere', true);

    return this.http.get<ActiuniPeHarta>('/api/harta/actiuni', { params });
  }

  detalii(slug: string): Observable<ActiuneDetalii> {
    return this.http.get<ActiuneDetalii>(`/api/actiuni/${encodeURIComponent(slug)}`);
  }
}
