export interface MaterialValidare {
  id: number;
  denumire: string;
}

export interface InscrisPentruValidare {
  inscriereId: string;
  nume: string;
  prenume: string;
  email: string;
}

export interface ListaValidare {
  actiuneId: string;
  titlu: string;
  status: string;
  inceput: string;
  sfarsit: string;
  durataOre: number;
  materiale: MaterialValidare[];
  inscrisi: InscrisPentruValidare[];
}

export interface DecizieInscriere {
  inscriereId: string;
  prezent: boolean;
  ore: number | null;
}

export interface CantitateRequest {
  materialId: number;
  kg: number;
}

export interface ValidareRequest {
  decizii: DecizieInscriere[];
  cantitati: CantitateRequest[];
}

export interface RaspunsValidare {
  actiuneId: string;
  status: string;
  prezenti: number;
  absenti: number;
}