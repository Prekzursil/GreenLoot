import { HttpErrorResponse } from '@angular/common/http';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { mesajEroareExport, numeFisierExportIstoric, salveazaFisier } from './export-csv';

// Exportul CSV al istoricului (CF-V17): numele fișierului, salvarea lui în browser și mesajul de eroare,
// care la un fișier trebuie citit din corpul binar al răspunsului.
describe('numeFisierExportIstoric', () => {
  it('poartă ziua de azi a utilizatorului, în format an-lună-zi', () => {
    expect(numeFisierExportIstoric(new Date(2026, 11, 16, 23, 30))).toBe('greenloot-istoric-2026-12-16.csv');
    expect(numeFisierExportIstoric(new Date(2026, 0, 5))).toBe('greenloot-istoric-2026-01-05.csv');
  });
});

describe('salveazaFisier', () => {
  let createObjectURL: ReturnType<typeof vi.fn>;
  let revokeObjectURL: ReturnType<typeof vi.fn>;
  let linkApasat: HTMLAnchorElement | undefined = undefined;

  beforeEach(() => {
    // jsdom nu implementează adresele temporare ale fișierelor; linkul de descărcare e reținut la apăsare
    createObjectURL = vi.fn(() => 'blob:http://localhost/adevarat');
    revokeObjectURL = vi.fn();
    linkApasat = undefined;
    vi.stubGlobal('URL', { createObjectURL, revokeObjectURL });
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      linkApasat = this;
    });
    vi.useFakeTimers();
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
  });

  it('creează un link de descărcare cu numele fișierului, îl apasă o singură dată și îl șterge', () => {
    const blob = new Blob(['a;b'], { type: 'text/csv' });

    salveazaFisier(blob, 'greenloot-istoric-2026-12-16.csv');

    expect(createObjectURL).toHaveBeenCalledWith(blob);
    expect(createObjectURL).toHaveBeenCalledTimes(1);
    expect(linkApasat).toBeDefined();
    expect(linkApasat?.download).toBe('greenloot-istoric-2026-12-16.csv');
    expect(linkApasat?.href).toBe('blob:http://localhost/adevarat');
    // linkul nu rămâne în pagină
    expect(linkApasat?.isConnected).toBe(false);
    expect(revokeObjectURL).not.toHaveBeenCalled();
  });

  it('eliberează adresa temporară după începerea descărcării', () => {
    salveazaFisier(new Blob(['x']), 'f.csv');

    vi.advanceTimersByTime(1000);

    expect(revokeObjectURL).toHaveBeenCalledWith('blob:http://localhost/adevarat');
  });
});

describe('mesajEroareExport', () => {
  const detalii = (status: number, body: unknown) =>
    new HttpErrorResponse({ status, statusText: 'Eroare', error: body, url: '/api/eu/istoric/export' });

  it('citește mesajul serverului din corpul binar al erorii', async () => {
    const corp = new Blob([JSON.stringify({ status: 403, title: 'Interzis', detail: 'Contul nu mai este activ.' })], {
      type: 'application/json'
    });

    expect(await mesajEroareExport(detalii(403, corp))).toBe('Contul nu mai este activ.');
  });

  it('când corpul binar nu e JSON, folosește mesajul după status', async () => {
    const pagina = new Blob(['<html>Bad gateway</html>'], { type: 'text/html' });

    expect(await mesajEroareExport(detalii(502, pagina))).toBe('Serverul nu răspunde. Încearcă din nou peste câteva momente.');
    expect(await mesajEroareExport(detalii(429, pagina))).toBe(
      'Ai trimis prea multe cereri. Așteaptă un minut, apoi încearcă din nou.'
    );
    expect(await mesajEroareExport(detalii(404, pagina))).toBe('A apărut o eroare. Încearcă din nou.');
  });

  it('când eroarea nu e binară, sunt regulile obișnuite ale aplicației', async () => {
    const text = 'Nu poți vedea istoricul altui voluntar.';

    expect(await mesajEroareExport(detalii(403, { status: 403, title: text, detail: text }))).toBe(text);
    expect(await mesajEroareExport(new Error('rețea'))).toBe('A apărut o eroare. Încearcă din nou.');
  });
});
