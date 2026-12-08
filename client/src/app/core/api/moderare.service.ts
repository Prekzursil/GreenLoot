import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import {
  ActiuneNevalidata,
  ActiunePropusa,
  CerereCoordonatorModerare,
  RaspunsModerare
} from '../models/moderare';

@Injectable({ providedIn: 'root' })
export class ModerareService {
  private readonly http = inject(HttpClient);

  cereriCoordonator(): Observable<CerereCoordonatorModerare[]> {
    return this.http.get<CerereCoordonatorModerare[]>('/api/admin/cereri-coordonator');
  }

  aprobaCoordonator(utilizatorId: string): Observable<RaspunsModerare> {
    return this.http.post<RaspunsModerare>(`/api/admin/cereri-coordonator/${utilizatorId}/aprobare`, {});
  }

  respingeCoordonator(utilizatorId: string, motiv: string): Observable<RaspunsModerare> {
    return this.http.post<RaspunsModerare>(`/api/admin/cereri-coordonator/${utilizatorId}/respingere`, { motiv });
  }

  actiuniPropuse(): Observable<ActiunePropusa[]> {
    return this.http.get<ActiunePropusa[]>('/api/admin/actiuni-propuse');
  }

  aprobaActiune(id: string): Observable<RaspunsModerare> {
    return this.http.post<RaspunsModerare>(`/api/admin/actiuni/${id}/aprobare`, {});
  }

  respingeActiune(id: string, motiv: string): Observable<RaspunsModerare> {
    return this.http.post<RaspunsModerare>(`/api/admin/actiuni/${id}/respingere`, { motiv });
  }

  actiuniNevalidate(): Observable<ActiuneNevalidata[]> {
    return this.http.get<ActiuneNevalidata[]>('/api/admin/actiuni-nevalidate');
  }
}
