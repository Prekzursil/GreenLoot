export interface XpPeMotiv {
  motiv: string;
  eticheta: string;
  xp: number;
}

export interface ParticipareIstoric {
  actiuneId: string;
  slug: string;
  titlu: string;
  oras: string;
  organizatie: string;
  inceput: string;
  sfarsit: string;
  ore: number;
  xp: number;
  frunze: number;
  detalii: XpPeMotiv[];
  nota: number | null;
}

export interface Istoric {
  nrParticipari: number;
  oreTotal: number;
  xpTotal: number;
  participari: ParticipareIstoric[];
}

export interface Boost {
  procent: number;
  acordataLa: string;
  expiraLa: string;
  actiune: string;
  slug: string;
  mesaj: string | null;
}
