import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { ProgresVoluntar } from '../models/progres';
import { InsignaVoluntar } from '../models/insigna';

// progresul și insignele voluntarului logat (token-ul îl pune interceptorul)
@Injectable({ providedIn: 'root' })
export class ProgresService {
  private readonly http = inject(HttpClient);

  // GET /api/eu/progres
  progres() {
    return this.http.get<ProgresVoluntar>('/api/eu/progres');
  }

  // GET /api/eu/insigne: obținute și neobținute
  insigne() {
    return this.http.get<InsignaVoluntar[]>('/api/eu/insigne');
  }
}
