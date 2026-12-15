import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { ActiuneCoordonator, MotivAnulare, RaspunsAnulare, ScorCoordonator } from '../models/panou-coordonator';

@Injectable({ providedIn: 'root' })
export class PanouCoordonatorService {
  private readonly http = inject(HttpClient);

  actiuni(): Observable<ActiuneCoordonator[]> {
    return this.http.get<ActiuneCoordonator[]>('/api/coordonator/actiuni');
  }

  scor(): Observable<ScorCoordonator> {
    return this.http.get<ScorCoordonator>('/api/coordonator/scor');
  }

  anuleaza(id: string, motiv: MotivAnulare): Observable<RaspunsAnulare> {
    return this.http.post<RaspunsAnulare>(`/api/actiuni/${id}/anulare`, { motiv });
  }
}
