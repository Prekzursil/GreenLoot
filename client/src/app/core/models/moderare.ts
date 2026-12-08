export interface CerereCoordonatorModerare {
  utilizatorId: string;
  nume: string;
  prenume: string;
  email: string;
  oras: string;
  institutie: string;
  institutieAcreditata: boolean;
  dataCererii: string;
}

export interface ActiunePropusa {
  id: string;
  titlu: string;
  descriere: string;
  instructiuni: string | null;
  echipament: string | null;
  tinuta: string | null;
  oras: string;
  regiune: string;
  lat: number;
  lng: number;
  inceput: string;
  sfarsit: string;
  nrLocuri: number;
  materiale: string[];
  organizatie: string;
  coordonatorId: string;
  coordonator: string;
  coordonatorEmail: string;
  creataLa: string;
}

export interface ActiuneNevalidata {
  id: string;
  titlu: string;
  oras: string;
  inceput: string;
  sfarsit: string;
  organizatie: string;
  coordonatorId: string;
  coordonator: string;
  coordonatorEmail: string;
  participanti: number;
}

export interface RaspunsModerare {
  mesaj: string;
}
