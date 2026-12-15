import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, shareReplay } from 'rxjs';
import { ContururiRegiuni, Liga, RegiuneClasament } from '../models/clasament';

@Injectable({ providedIn: 'root' })
export class ClasamenteService {
  private readonly http = inject(HttpClient);

  // fișier static, nu se schimbă cât timp aplicația e deschisă
  private readonly contururi$ = this.http.get<ContururiRegiuni>('harta/regiuni.geojson').pipe(shareReplay(1));

  regiuni(): Observable<RegiuneClasament[]> {
    return this.http.get<RegiuneClasament[]>('/api/clasamente/regiuni');
  }

  liga(): Observable<Liga> {
    return this.http.get<Liga>('/api/clasamente/liga');
  }

  contururi(): Observable<ContururiRegiuni> {
    return this.contururi$;
  }
}
