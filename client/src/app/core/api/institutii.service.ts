import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, shareReplay } from 'rxjs';
import { Institutie } from '../models/institutie';

@Injectable({ providedIn: 'root' })
export class InstitutiiService {
  private readonly http = inject(HttpClient);

  private readonly institutii$ = this.http.get<Institutie[]>('/api/institutii').pipe(shareReplay(1));

  toate(): Observable<Institutie[]> {
    return this.institutii$;
  }
}
