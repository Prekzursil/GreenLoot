// Progresul voluntarului (W04). Va veni din GET /api/eu/progres.
// Toate valorile se calculează pe server din registrul de puncte (raportul de proiectare, 6.6).
export interface ProgresVoluntar {
  nume: string;               // prenumele, afișat pe container
  nivel: number;              // 1–5
  xp: number;
  sticleInContainer: number;  // câte sticle sunt acum în container
  capacitate: number;         // la câte sticle se golește containerul
  golitDe: number;            // de câte ori s-a umplut și golit
  sticleTotal: number;
  serieLuni: number;          // seria lunară (3.5.4)
  fiabilitate: number;        // indicele R, între 0 și 1 (3.5.7)
  ultimeleSticle: { actiune: string; data: string; sticle: number }[];
  insigne: string[];
}

// starea unui cont nou (E1 din 3.5.3): containerul gol, nivelul 1, R = 1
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
