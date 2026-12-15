export interface Notificare {
  id: number;
  tip: string;
  mesaj: string;
  link: string | null;
  citita: boolean;
  creataLa: string;
}

export interface ListaNotificari {
  necitite: number;
  elemente: Notificare[];
}
