// Răspunsul GET /api/eu/insigne (server: Application/Progres/ProgresDto.cs, InsignaDto).
export interface InsignaVoluntar {
  cod: string;
  nume: string;
  descriere: string;   // condiția de obținere
  element: string;     // elementul vizual (insigna.element_copac)
  obtinuta: boolean;
  obtinutaLa: string | null;
}
