export type StatusInscriere =
  | 'INSCRIS'
  | 'RETRAS'
  | 'PREZENT_NEVALIDAT'
  | 'VALIDAT'
  | 'ABSENT'
  | 'ANULAT';

export interface RaspunsInscriere {
  statusInscriere: StatusInscriere;
  locuriLibere: number;
  // la retragere: adevărat când a fost făcută la mai puțin de 24 de ore înainte de începutul acțiunii
  retragereTarzie?: boolean;
}

export interface InscriereMea {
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
  status: StatusInscriere;
  statusActiune: string;
  eticheta: string;
  inscrisLa: string;
  notaMea: number | null;
  poateEvalua: boolean;
  evaluarePanaLa: string | null;
}

export interface InscrieriMele {
  viitoare: InscriereMea[];
  incheiate: InscriereMea[];
}