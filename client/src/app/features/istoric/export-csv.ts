import { HttpErrorResponse } from '@angular/common/http';
import { ProblemaApi, mesajDeLaServer, mesajEroare } from '../../core/util/erori-api';
import { dataIso } from '../../core/util/materiale';

// Descărcarea fișierului CSV al istoricului (CF-V17), separată de componentă, ca să poată fi verificată.

// „greenloot-istoric-2026-12-16.csv”, cu ziua de azi a utilizatorului
export function numeFisierExportIstoric(data: Date): string {
  return `greenloot-istoric-${dataIso(data)}.csv`;
}

// adresa temporară a fișierului, un link de descărcare apăsat o singură dată, apoi adresa se eliberează.
// Eliberarea e amânată: unele browsere încă mai citesc din adresă în clipa în care începe descărcarea.
export function salveazaFisier(blob: Blob, nume: string): void {
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = nume;
  link.hidden = true;
  document.body.appendChild(link);
  link.click();
  link.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}

// La un export eșuat corpul erorii vine ca Blob (cererea e cu responseType 'blob'), deci mesajul scris de
// server se citește întâi din textul lui; în rest sunt aceleași reguli ca la orice cerere.
export async function mesajEroareExport(e: unknown): Promise<string> {
  if (e instanceof HttpErrorResponse && e.error instanceof Blob) {
    try {
      const problema = JSON.parse(await e.error.text()) as ProblemaApi;
      const caText = new HttpErrorResponse({
        error: problema,
        status: e.status,
        statusText: e.statusText,
        url: e.url ?? undefined
      });
      const dinServer = mesajDeLaServer(caText);
      if (dinServer) {
        return dinServer;
      }
    } catch {
      // corpul nu e JSON (de exemplu o pagină de eroare a proxy-ului): rămâne mesajul după status
    }
  }
  return mesajEroare(e);
}
