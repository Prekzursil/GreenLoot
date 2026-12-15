import type { FeatureCollection, MultiPolygon, Polygon } from 'geojson';

export interface RegiuneClasament {
  regiuneId: number;
  nume: string;
  esteRegiuneaMea: boolean;
  scor: number | null;
  xp30Zile: number;
  voluntari30Zile: number;
  actiuni30Zile: number;
  obiectivKgAnual: number | null;
  kg12Luni: number;
  actiuni12Luni: number;
  voluntari12Luni: number;
  procent: number | null;
}

// regiuneId null = regiune care nu e încă în baza de date, afișată „În curând” (Figura 4b)
export interface ProprietatiContur {
  regiuneId: number | null;
  nume?: string;
  centru: [number, number];
}

export type ContururiRegiuni = FeatureCollection<Polygon | MultiPolygon, ProprietatiContur>;

export interface LocLiga {
  pozitie: number;
  initiale: string;
  xp: number;
  esteEu: boolean;
}

export interface Liga {
  nivel: string;
  inceputLuna: string;
  nrVoluntari: number;
  primii: LocLiga[];
  eu: LocLiga;
}
