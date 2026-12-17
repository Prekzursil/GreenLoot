import { HttpErrorResponse } from '@angular/common/http';

export interface ProblemaApi {
  title?: string;
  status?: number;
  detail?: string;
  // codul stabil al erorii, când serverul îl trimite (ex. regula de afaceri încălcată)
  code?: string;
  errors?: Record<string, string[]>;
}

function text(valoare: unknown): string | null {
  return typeof valoare === 'string' && valoare.trim() ? valoare.trim() : null;
}

// Mesajul scris de server pentru utilizator (răspunsul ProblemDetails), mereu în română:
// întâi `detail` (regulile de afaceri, blocarea contului, limita de cereri, contul schimbat),
// apoi prima eroare de pe un câmp. `title` se folosește doar la problemele fără erori pe câmpuri:
// la cele de validare el e textul implicit, în engleză, al serverului.
export function mesajDeLaServer(e: HttpErrorResponse): string | null {
  const problema = e.error as ProblemaApi | null;
  if (!problema || typeof problema !== 'object') {
    return null;
  }

  const dinDetaliu = text(problema.detail);
  if (dinDetaliu) {
    return dinDetaliu;
  }

  const peCampuri = Object.values(problema.errors ?? {}).flat().map(text).filter((m): m is string => !!m);
  if (peCampuri.length > 0) {
    return peCampuri[0];
  }

  return problema.errors ? null : text(problema.title);
}

// pentru cazurile în care serverul nu a putut trimite un mesaj (răspuns gol al unei limite
// sau al unui proxy): aceleași reguli ca pe server
const MESAJE_STATUS: Record<number, string> = {
  401: 'Sesiunea a expirat. Autentifică-te din nou.',
  423: 'Contul este blocat temporar, după prea multe încercări eșuate. Reîncearcă peste 10 minute.',
  429: 'Ai trimis prea multe cereri. Așteaptă un minut, apoi încearcă din nou.'
};

export function mesajEroare(e: unknown): string {
  if (e instanceof HttpErrorResponse) {
    if (e.status === 0 || e.status >= 500) {
      return 'Serverul nu răspunde. Încearcă din nou peste câteva momente.';
    }
    return mesajDeLaServer(e) ?? MESAJE_STATUS[e.status] ?? 'A apărut o eroare. Încearcă din nou.';
  }
  return 'A apărut o eroare. Încearcă din nou.';
}

export function eroriPeCampuri(e: unknown): Record<string, string[]> {
  if (!(e instanceof HttpErrorResponse)) return {};
  const erori = (e.error as ProblemaApi | null)?.errors ?? {};
  const rezultat: Record<string, string[]> = {};
  for (const [cheie, mesaje] of Object.entries(erori)) {
    rezultat[cheie.charAt(0).toLowerCase() + cheie.slice(1)] = mesaje;
  }
  return rezultat;
}
