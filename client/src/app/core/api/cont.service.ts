import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { DateContulMeu, ModificareCont, SchimbareParola } from '../models/cont';

@Injectable({ providedIn: 'root' })
export class ContService {
  private readonly http = inject(HttpClient);

  date(): Observable<DateContulMeu> {
    return this.http.get<DateContulMeu>('/api/cont');
  }

  modifica(cerere: ModificareCont): Observable<DateContulMeu> {
    return this.http.put<DateContulMeu>('/api/cont', cerere);
  }

  schimbaParola(cerere: SchimbareParola): Observable<void> {
    return this.http.put<void>('/api/cont/parola', cerere);
  }
}
