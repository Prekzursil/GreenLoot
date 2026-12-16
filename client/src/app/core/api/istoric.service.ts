import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { Boost, Istoric } from '../models/istoric';

@Injectable({ providedIn: 'root' })
export class IstoricService {
  private readonly http = inject(HttpClient);

  istoric(): Observable<Istoric> {
    return this.http.get<Istoric>('/api/eu/istoric');
  }

  // fișierul CSV al istoricului (CF-V17), cu aceleași participări ca istoricul afișat
  exportCsv(): Observable<Blob> {
    return this.http.get('/api/eu/istoric/export', { responseType: 'blob' });
  }

  boost(): Observable<Boost[]> {
    return this.http.get<Boost[]>('/api/eu/boost');
  }
}
