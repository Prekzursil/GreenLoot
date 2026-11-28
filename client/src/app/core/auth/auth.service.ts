import { Injectable, computed, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, tap } from 'rxjs';
import {
  AutentificareRequest,
  AutentificareResponse,
  InregistrareRequest,
  Rol
} from '../models/auth';

// cheia sub care se păstrează sesiunea în browser (rămâne și după închiderea tab-ului)
const CHEIE_SESIUNE = 'greenloot.sesiune';

// Autentificarea în client (A1): login, logout și păstrarea token-ului
// Sesiunea este răspunsul serverului (token + utilizator), deci token-ul nu trebuie decodat
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);

  private readonly sesiune = signal<AutentificareResponse | null>(null);
  private temporizator?: ReturnType<typeof setTimeout>;

  // utilizatorul logat (null dacă nu e nimeni logat), pentru meniu și ecrane
  readonly utilizator = computed(() => this.sesiune()?.utilizator ?? null);
  readonly esteLogat = computed(() => this.sesiune() !== null);
  readonly rol = computed<Rol | null>(() => this.utilizator()?.rol ?? null);

  constructor() {
    // sesiunea salvată la o vizită anterioară, dacă nu a expirat
    const salvata = this.citesteSesiunea();
    if (salvata) {
      this.porneste(salvata);
    }
  }

  autentificare(cerere: AutentificareRequest): Observable<AutentificareResponse> {
    return this.http
      .post<AutentificareResponse>('/api/auth/autentificare', cerere)
      .pipe(tap(raspuns => this.salveaza(raspuns)));
  }

  // după înregistrare utilizatorul este logat direct (serverul întoarce și token-ul)
  inregistrare(cerere: InregistrareRequest): Observable<AutentificareResponse> {
    return this.http
      .post<AutentificareResponse>('/api/auth/inregistrare', cerere)
      .pipe(tap(raspuns => this.salveaza(raspuns)));
  }

  // logout: token-ul se șterge din browser (pe server nu e nimic de închis)
  iesire(): void {
    clearTimeout(this.temporizator);
    this.sesiune.set(null);
    try {
      localStorage.removeItem(CHEIE_SESIUNE);
    } catch {
      // browserul nu permite accesul la localStorage
    }
  }

  // token-ul pentru cererile la API (folosit de interceptor)
  token(): string | null {
    return this.sesiune()?.token ?? null;
  }

  // unde ajunge utilizatorul după login: pagina de unde a venit (returnUrl) sau ecranul rolului său
  destinatieDupaLogin(returnUrl?: string | null): string {
    if (returnUrl && this.esteAdresaInterna(returnUrl)) {
      return returnUrl;
    }
    return this.ecranPrincipal(this.rol());
  }

  // ecranul principal al fiecărui rol (raport, 5.2). Panoul coordonatorului (W07) și moderarea (W10)
  // vin în Sprint 2; până atunci toate rolurile ajung la lista acțiunilor
  ecranPrincipal(_rol: Rol | null): string {
    return '/';
  }

  private salveaza(raspuns: AutentificareResponse): void {
    try {
      localStorage.setItem(CHEIE_SESIUNE, JSON.stringify(raspuns));
    } catch {
      // fără localStorage sesiunea ține doar până la reîncărcarea paginii
    }
    this.porneste(raspuns);
  }

  // activează sesiunea și o închide automat când expiră token-ul
  private porneste(raspuns: AutentificareResponse): void {
    clearTimeout(this.temporizator);
    this.sesiune.set(raspuns);
    // setTimeout acceptă cel mult ~24 de zile; token-ul expiră după câteva ore
    const ramas = Math.min(new Date(raspuns.expiraLa).getTime() - Date.now(), 2_147_483_647);
    this.temporizator = setTimeout(() => this.iesire(), ramas);
  }

  private citesteSesiunea(): AutentificareResponse | null {
    try {
      const text = localStorage.getItem(CHEIE_SESIUNE);
      if (!text) return null;
      const sesiune = JSON.parse(text) as AutentificareResponse;
      if (!sesiune.token || !(new Date(sesiune.expiraLa).getTime() > Date.now())) {
        localStorage.removeItem(CHEIE_SESIUNE);
        return null;
      }
      return sesiune;
    } catch {
      return null;
    }
  }

  // doar adrese din aplicație (ex. /a/slug), ca returnUrl să nu poată trimite pe alt site:
  // încep cu un singur '/', fără backslash sau spații (browserul le tratează ca '/' sau le ignoră);
  // paginile de login și înregistrare nu au sens ca destinație după login
  private esteAdresaInterna(url: string): boolean {
    return (
      url.startsWith('/') &&
      !url.startsWith('//') &&
      !/[\\\s]/.test(url) &&
      !url.startsWith('/autentificare') &&
      !url.startsWith('/inregistrare')
    );
  }
}
