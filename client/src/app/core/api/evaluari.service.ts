import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { EvaluareCerere, EvaluareRaspuns } from '../models/evaluare';

@Injectable({ providedIn: 'root' })
export class EvaluariService {
  private readonly http = inject(HttpClient);

  evalueaza(actiuneId: string, cerere: EvaluareCerere): Observable<EvaluareRaspuns> {
    return this.http.post<EvaluareRaspuns>(`/api/actiuni/${actiuneId}/feedback`, cerere);
  }
}
