// Răspunsul GET /api/eu/progres (server: Application/Progres/ProgresDto.cs).
// Toate valorile se calculează pe server din registrul de puncte (raportul de proiectare, 6.6).
export interface ProgresVoluntar {
  nume: string;
  nivel: number;
  numeNivel?: string;
  xp: number;
  xpNivelCurent?: number;
  xpNivelUrmator?: number | null;
  frunze?: number;
  sticleInContainer: number;
  capacitate: number;
  golitDe: number;
  sticleTotal: number;
  serieLuni: number;
  fiabilitate: number;
  ultimeleSticle: { actiune: string; data: string; sticle: number }[];
  insigne: string[];
}

export const PROGRES_INITIAL: ProgresVoluntar = {
  nume: '',
  nivel: 1,
  xp: 0,
  sticleInContainer: 0,
  capacitate: 100,
  golitDe: 0,
  sticleTotal: 0,
  serieLuni: 0,
  fiabilitate: 1,
  ultimeleSticle: [],
  insigne: []
};
