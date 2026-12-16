import { RangCoordonator } from './actiune';

// un coordonator din secțiunea „Coordonatori apreciați în regiunea ta” (GET /api/coordonatori-apreciati)
export interface CoordonatorApreciat {
  nume: string;
  prenume: string;
  institutie: string;
  rang: RangCoordonator;
  scor: number;
  oras: string;
}
