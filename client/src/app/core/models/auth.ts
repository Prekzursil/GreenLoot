// Contractul pentru autentificare: forma JSON-ului de la /api/auth (A1, la fel ca DTO-urile de pe server)

// rolurile care se pot autentifica (contul tehnic SISTEM nu are login)
export type Rol = 'VOLUNTAR' | 'COORDONATOR' | 'ADMIN';

// POST /api/auth/autentificare
export interface AutentificareRequest {
  email: string;
  parola: string;
}

// POST /api/auth/inregistrare
export interface InregistrareRequest {
  nume: string;
  prenume: string;
  email: string;
  parola: string;
  orasId: number;
  consimtamantGdpr: boolean;
}

export interface UtilizatorAutentificat {
  id: string;
  email: string;
  nume: string;
  prenume: string;
  rol: Rol;
}

// răspunsul la autentificare și la înregistrare
export interface AutentificareResponse {
  token: string;
  expiraLa: string;       // ISO 8601, UTC
  utilizator: UtilizatorAutentificat;
}
