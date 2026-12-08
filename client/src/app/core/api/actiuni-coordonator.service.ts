import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  ActiuneFormular,
  ActiuneRequest,
  Material,
  RaspunsActiune
} from '../models/actiune-coordonator';

@Injectable({ providedIn: 'root' })
export class ActiuniCoordonatorService {
  private readonly http = inject(HttpClient);

  materiale(): Observable<Material[]> {
    return this.http.get<Material[]>('/api/materiale');
  }

  pentruFormular(id: string): Observable<ActiuneFormular> {
    return this.http.get<ActiuneFormular>(`/api/actiuni/${id}/formular`);
  }

  propune(cerere: ActiuneRequest): Observable<RaspunsActiune> {
    return this.http.post<RaspunsActiune>('/api/actiuni', cerere);
  }

  modifica(id: string, cerere: ActiuneRequest): Observable<RaspunsActiune> {
    return this.http.put<RaspunsActiune>(`/api/actiuni/${id}`, cerere);
  }
}