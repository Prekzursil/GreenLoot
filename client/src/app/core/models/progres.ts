export interface ProgresVoluntar {
  nume: string;
  nivel: number;
  xp: number;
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
