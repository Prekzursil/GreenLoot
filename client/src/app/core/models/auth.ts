
export type Rol = 'VOLUNTAR' | 'COORDONATOR' | 'ADMIN';

export interface AutentificareRequest {
  email: string;
  parola: string;
}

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

export interface AutentificareResponse {
  token: string;
  expiraLa: string;
  utilizator: UtilizatorAutentificat;
}
