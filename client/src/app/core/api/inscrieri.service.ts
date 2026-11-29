import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { InscrieriMele, RaspunsInscriere } from '../models/inscriere';

@Injectable({ providedIn: 'root' })
export class InscrieriService {
  private readonly http = inject(HttpClient);

  inscrie(actiuneId: string): Observable<RaspunsInscriere> {
    return this.http.post<RaspunsInscriere>(`/api/actiuni/${actiuneId}/inscrieri`, {});
  }

  retrage(actiuneId: string): Observable<RaspunsInscriere> {
    return this.http.delete<RaspunsInscriere>(`/api/actiuni/${actiuneId}/inscrieri`);
  }

  actiunileMele(): Observable<InscrieriMele> {
    return this.http.get<InscrieriMele>('/api/eu/inscrieri');
  }
}