// ce trimite formularul W08
export interface ActiuneRequest {
  titlu: string;
  orasId: number;
  descriere: string | null;
  inceput: string;
  sfarsit: string;
  nrLocuri: number;
  materialeIds: number[];
  echipament: string | null;
  tinuta: string | null;
  instructiuni: string | null;
  lat: number | null;
  lng: number | null;
}

// ce primește formularul când modifici o acțiune
export interface ActiuneFormular {
  id: string;
  slug: string;
  status: string;
  titlu: string;
  orasId: number;
  descriere: string;
  inceput: string;
  sfarsit: string;
  nrLocuri: number;
  materialeIds: number[];
  echipament: string | null;
  tinuta: string | null;
  instructiuni: string | null;
  lat: number;
  lng: number;
  nrInscrisi: number;
  motivRespingere: string | null;
}

export interface RaspunsActiune {
  id: string;
  slug: string;
  status: string;
}

export interface Material {
  id: number;
  denumire: string;
}