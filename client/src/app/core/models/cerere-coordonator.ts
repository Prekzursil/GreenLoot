export interface CerereCoordonatorRequest {
  nume: string;
  prenume: string;
  email: string;
  parola: string;
  orasId: number;
  institutieId: number;
  consimtamantGdpr: boolean;
}

export interface CerereCoordonatorResponse {
  mesaj: string;
}
