export type StatusActiuneCoordonator =
  | 'PROPUSA'
  | 'APROBATA'
  | 'RESPINSA'
  | 'ANULATA'
  | 'DESFASURATA'
  | 'VALIDATA'
  | 'NEVALIDATA';

export type MotivAnulare = 'METEO' | 'FORTA_MAJORA' | 'ALTUL';

export interface ActiuneCoordonator {
  id: string;
  slug: string;
  titlu: string;
  oras: string;
  inceput: string;
  sfarsit: string;
  nrLocuri: number;
  nrInscrisi: number;
  status: StatusActiuneCoordonator;
  motivRespingere: string | null;
  motivAnulare: MotivAnulare | null;
  anulataLa: string | null;
  poateModifica: boolean;
  poateAnula: boolean;
  poateValida: boolean;
}

export interface RaspunsAnulare {
  mesaj: string;
}
