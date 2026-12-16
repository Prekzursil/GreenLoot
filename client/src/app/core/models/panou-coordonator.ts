import { RangCoordonator } from './actiune';

export type StatusActiuneCoordonator =
  | 'PROPUSA'
  | 'APROBATA'
  | 'RESPINSA'
  | 'ANULATA'
  | 'DESFASURATA'
  | 'VALIDATA'
  | 'NEVALIDATA';

export type MotivAnulare = 'METEO' | 'FORTA_MAJORA' | 'ALTUL';

export interface ScorCoordonator {
  scor: number;
  rang: RangCoordonator;
  nrActiuniValidate: number;
  notaMedie: number | null;
  nrNote: number;
  componente: {
    feedback: number;
    prezenta: number;
    promptitudine: number;
    revenire: number;
    volum: number;
  };
  rangUrmator: RangCoordonator | null;
  puncteLipsa: number | null;
  actiuniLipsa: number | null;
}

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

// răspunsul la POST /api/actiuni/{id}/anunt (CF-C08): câți voluntari înscriși au primit notificarea
export interface RaspunsAnunt {
  notificari: number;
}
