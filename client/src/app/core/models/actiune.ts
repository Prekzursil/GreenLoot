
export interface ActiuneSumar {
  id: string;
  slug: string;
  titlu: string;
  orasId: number;
  oras: string;
  regiuneId: number;
  regiune: string;
  inceput: string;
  sfarsit: string;
  nrLocuri: number;
  locuriLibere: number;
  materiale: string[];
  organizatie: string;
  // completat în lista de acțiuni și în detalii; lipsește în „Acțiunile mele”
  scorCoordonator?: ScorCoordonatorScurt | null;
}

export interface ActiuneDetalii extends ActiuneSumar {
  descriere: string;
  instructiuni: string | null;
  echipament: string | null;
  tinuta: string | null;
  lat: number;
  lng: number;
  statusInscriereMea?: string | null;
  status?: string;
}

export interface FiltreActiuni {
  regiuneId?: number;
  orasId?: number;
  dataDe?: string;
  dataPana?: string;
  // id-ul materialului colectat și, la adevărat, doar acțiunile care mai au locuri libere (CF-V02)
  material?: number;
  doarLocuriLibere?: boolean;
  ordonare?: OrdonareActiuni;
  pagina: number;
  dimensiunePagina: number;
}

export interface Pagina<T> {
  elemente: T[];
  total: number;
  pagina: number;
  dimensiunePagina: number;
}

export interface ActiunePeHarta {
  id: string;
  slug: string;
  titlu: string;
  orasId: number;
  oras: string;
  regiuneId: number;
  regiune: string;
  inceput: string;
  sfarsit: string;
  lat: number;
  lng: number;
}

export interface ActiuniPeHarta {
  elemente: ActiunePeHarta[];
  total: number;
}

export type OrdonareActiuni = 'relevanta' | 'data' | 'apropiere' | 'scor';

export type RangCoordonator = 'NOU' | 'GRADINAR' | 'SILVICULTOR' | 'PAZITOR';

export interface ScorCoordonatorScurt {
  rang: RangCoordonator;
  scor: number;
  notaMedie: number | null;
  nrNote: number;
}
