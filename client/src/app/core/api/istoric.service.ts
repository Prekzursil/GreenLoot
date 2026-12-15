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

  boost(): Observable<Boost[]> {
    return this.http.get<Boost[]>('/api/eu/boost');
  }
}
