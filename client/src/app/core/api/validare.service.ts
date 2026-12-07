import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ListaValidare, RaspunsValidare, ValidareRequest } from '../models/validare';

@Injectable({ providedIn: 'root' })
export class ValidareService {
  private readonly http = inject(HttpClient);

  lista(actiuneId: string): Observable<ListaValidare> {
    return this.http.get<ListaValidare>(`/api/actiuni/${actiuneId}/inscrieri`);
  }

  valideaza(actiuneId: string, cerere: ValidareRequest): Observable<RaspunsValidare> {
    return this.http.post<RaspunsValidare>(`/api/actiuni/${actiuneId}/validare`, cerere);
  }
}