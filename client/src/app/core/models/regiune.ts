// GET /api/regiuni
export interface Oras {
  id: number;
  nume: string;
}

export interface Regiune {
  id: number;
  nume: string;
  orase: Oras[];
}
