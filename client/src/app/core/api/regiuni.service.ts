import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, shareReplay } from 'rxjs';
import { Regiune } from '../models/regiune';

@Injectable({ providedIn: 'root' })
export class RegiuniService {
  private readonly http = inject(HttpClient);

  private readonly regiuni$ = this.http.get<Regiune[]>('/api/regiuni').pipe(shareReplay(1));

  toate(): Observable<Regiune[]> {
    return this.regiuni$;
  }
}
