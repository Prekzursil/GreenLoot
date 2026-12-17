import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { CoordonatorApreciat } from '../models/coordonator-apreciat';

@Injectable({ providedIn: 'root' })
export class CoordonatoriApreciatiService {
  private readonly http = inject(HttpClient);

  // „Coordonatori apreciați în regiunea ta” (W02): cel mult trei, după scor; goală când nu există niciunul
  apreciati(): Observable<CoordonatorApreciat[]> {
    return this.http.get<CoordonatorApreciat[]>('/api/coordonatori-apreciati');
  }
}
