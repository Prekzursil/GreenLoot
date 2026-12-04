import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { ProgresVoluntar } from '../models/progres';

// GET /api/eu/progres: progresul voluntarului logat (token-ul îl pune interceptorul)
@Injectable({ providedIn: 'root' })
export class ProgresService {
  private readonly http = inject(HttpClient);

  progres() {
    return this.http.get<ProgresVoluntar>('/api/eu/progres');
  }
}
