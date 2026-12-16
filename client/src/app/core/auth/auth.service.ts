import { Injectable, computed, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, tap } from 'rxjs';
import {
  AutentificareRequest,
  AutentificareResponse,
  InregistrareRequest,
  Rol
} from '../models/auth';
import { NotificariService } from '../api/notificari.service';

const CHEIE_SESIUNE = 'greenloot.sesiune';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly notificari = inject(NotificariService);

  private readonly sesiune = signal<AutentificareResponse | null>(null);
  private temporizator?: ReturnType<typeof setTimeout>;

  readonly utilizator = computed(() => this.sesiune()?.utilizator ?? null);
  readonly esteLogat = computed(() => this.sesiune() !== null);
  readonly rol = computed<Rol | null>(() => this.utilizator()?.rol ?? null);

  // de ce a ajuns utilizatorul pe ecranul de autentificare după o deconectare forțată
  // (sesiune expirată sau cont schimbat: parolă, rol); ecranul de autentificare îl arată o singură dată
  readonly anuntReautentificare = signal<string | null>(null);

  constructor() {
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

  inregistrare(cerere: InregistrareRequest): Observable<AutentificareResponse> {
    return this.http
      .post<AutentificareResponse>('/api/auth/inregistrare', cerere)
      .pipe(tap(raspuns => this.salveaza(raspuns)));
  }

  // Singura funcție care încheie sesiunea; o folosesc butonul „Ieșire”, răspunsul 401 din
  // interceptor și expirarea tokenului. Șterge tokenul și datele utilizatorului, apoi starea
  // ținută de restul aplicației (notificările și numărul de necitite), ca să nu rămână nimic
  // de la utilizatorul anterior pe ecranul de autentificare.
  iesire(): void {
    clearTimeout(this.temporizator);
    this.sesiune.set(null);
    try {
      localStorage.removeItem(CHEIE_SESIUNE);
    } catch {
    }
    this.notificari.goleste();
  }

  // după modificarea numelui în Contul meu, fără o nouă autentificare
  actualizeazaNumele(nume: string, prenume: string): void {
    const sesiune = this.sesiune();
    if (!sesiune) return;

    const actualizata = { ...sesiune, utilizator: { ...sesiune.utilizator, nume, prenume } };
    this.sesiune.set(actualizata);
    try {
      localStorage.setItem(CHEIE_SESIUNE, JSON.stringify(actualizata));
    } catch {
    }
  }

  token(): string | null {
    return this.sesiune()?.token ?? null;
  }

  destinatieDupaLogin(returnUrl?: string | null): string {
    if (returnUrl && this.esteAdresaInterna(returnUrl)) {
      return returnUrl;
    }
    return this.ecranPrincipal(this.rol());
  }

  // ecranul principal al fiecărui rol (raport, 5.2)
  ecranPrincipal(rol: Rol | null): string {
    switch (rol) {
      case 'COORDONATOR':
        return '/coordonator';
      case 'ADMIN':
        return '/admin/moderare';
      default:
        return '/';
    }
  }

  private salveaza(raspuns: AutentificareResponse): void {
    try {
      localStorage.setItem(CHEIE_SESIUNE, JSON.stringify(raspuns));
    } catch {
    }
    this.anuntReautentificare.set(null);
    this.porneste(raspuns);
  }

  private porneste(raspuns: AutentificareResponse): void {
    clearTimeout(this.temporizator);
    this.sesiune.set(raspuns);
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
