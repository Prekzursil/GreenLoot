import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { CerereCoordonatorRequest, CerereCoordonatorResponse } from '../models/cerere-coordonator';

@Injectable({ providedIn: 'root' })
export class CereriCoordonatorService {
  private readonly http = inject(HttpClient);

  trimite(cerere: CerereCoordonatorRequest): Observable<CerereCoordonatorResponse> {
    return this.http.post<CerereCoordonatorResponse>('/api/cereri-coordonator', cerere);
  }
}
