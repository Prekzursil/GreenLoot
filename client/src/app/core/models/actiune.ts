// Contractul pentru acțiuni: forma JSON-ului întors de API.
// Se stabilește împreună cu Daria (care face endpoint-urile) înainte de implementare.

// un element din lista de acțiuni (W02): GET /api/actiuni
export interface ActiuneSumar {
  id: string;
  slug: string;
  titlu: string;
  orasId: number;
  oras: string;
  regiuneId: number;
  regiune: string;
  inceput: string;        // ISO 8601, UTC
  sfarsit: string;        // ISO 8601, UTC
  nrLocuri: number;
  locuriLibere: number;
  materiale: string[];    // ex. ["Plastic", "Sticlă"]
  organizatie: string;    // instituția coordonatorului
}

// pagina de detalii (W03): GET /api/actiuni/{slug}
export interface ActiuneDetalii extends ActiuneSumar {
  descriere: string;
  instructiuni: string | null;
  echipament: string | null;
  tinuta: string | null;
  lat: number;
  lng: number;
  statusInscriereMea?: string | null;
}

// filtrele trimise ca query string la GET /api/actiuni
export interface FiltreActiuni {
  regiuneId?: number;
  orasId?: number;
  dataDe?: string;        // yyyy-MM-dd
  dataPana?: string;      // yyyy-MM-dd
  pagina: number;         // de la 1
  dimensiunePagina: number;
}

// răspuns paginat
export interface Pagina<T> {
  elemente: T[];
  total: number;
  pagina: number;
  dimensiunePagina: number;
}
