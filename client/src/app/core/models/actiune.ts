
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
