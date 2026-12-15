import { Rol } from './auth';

export interface DateContulMeu {
  email: string;
  nume: string;
  prenume: string;
  rol: Rol;
  orasId: number;
  oras: string;
  regiune: string;
  institutie: string | null;
  consimtamantLa: string | null;
  creatLa: string;
  orasModificabilDin: string | null;
}

export interface ModificareCont {
  nume: string;
  prenume: string;
  orasId: number;
}

export interface SchimbareParola {
  parolaCurenta: string;
  parolaNoua: string;
}
