import { HttpErrorResponse } from '@angular/common/http';

export interface ProblemaApi {
  title?: string;
  status?: number;
  detail?: string;
  errors?: Record<string, string[]>;
}

export function mesajEroare(e: unknown): string {
  if (e instanceof HttpErrorResponse) {
    if (e.status === 0 || e.status >= 500) {
      return 'Serverul nu răspunde. Încearcă din nou peste câteva momente.';
    }
    const problema = e.error as ProblemaApi | null;
    if (problema?.detail) {
      return problema.detail;
    }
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
