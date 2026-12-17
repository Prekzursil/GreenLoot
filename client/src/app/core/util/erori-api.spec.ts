import { HttpErrorResponse } from '@angular/common/http';
import { describe, expect, it } from 'vitest';
import { eroriPeCampuri, mesajDeLaServer, mesajEroare } from './erori-api';

function eroare(status: number, body: unknown): HttpErrorResponse {
  return new HttpErrorResponse({ status, statusText: 'Eroare', error: body, url: '/api/test' });
}

const generic = 'A apărut o eroare. Încearcă din nou.';

describe('mesajEroare', () => {
  it('arată mesajul serverului pentru o regulă de afaceri încălcată (title și detail)', () => {
    const text = 'Anunțurile se trimit doar la o acțiune aprobată.';
    expect(mesajEroare(eroare(409, { status: 409, title: text, detail: text }))).toBe(text);
  });

  it('arată detail și când title e textul implicit al serverului', () => {
    const e = eroare(403, { status: 403, title: 'Forbidden', detail: 'Poți trimite anunțuri doar la acțiunile tale.' });
    expect(mesajEroare(e)).toBe('Poți trimite anunțuri doar la acțiunile tale.');
  });

  it('arată mesajul serverului și pentru 404 și 400', () => {
    expect(mesajEroare(eroare(404, { detail: 'Acțiunea nu a fost găsită.' }))).toBe('Acțiunea nu a fost găsită.');
    expect(mesajEroare(eroare(400, { detail: 'Motivul respingerii este obligatoriu.' }))).toBe(
      'Motivul respingerii este obligatoriu.'
    );
  });

  it('preferă mesajul românesc de pe câmp, nu title-ul implicit în engleză', () => {
    const e = eroare(400, {
      status: 400,
      title: 'One or more validation errors occurred.',
      errors: { Mesaj: ['Mesajul anunțului este obligatoriu.'] }
    });
    expect(mesajEroare(e)).toBe('Mesajul anunțului este obligatoriu.');
  });

  it('nu arată title-ul implicit în engleză când validarea nu aduce niciun mesaj', () => {
    const e = eroare(400, { status: 400, title: 'One or more validation errors occurred.', errors: {} });
    expect(mesajEroare(e)).toBe(generic);
  });

  it('folosește title când e singurul text al problemei', () => {
    expect(mesajEroare(eroare(409, { status: 409, title: 'Datele au fost modificate între timp.' }))).toBe(
      'Datele au fost modificate între timp.'
    );
  });

  it('blocarea contului: mesajul serverului la 423', () => {
    const text = 'Contul este blocat temporar, după prea multe încercări eșuate. Reîncearcă în maximum 9 min.';
    expect(mesajEroare(eroare(423, { status: 423, title: text, detail: text }))).toBe(text);
  });

  it('limita de cereri: mesajul serverului la 429', () => {
    const e = eroare(429, { status: 429, title: 'Prea multe cereri', detail: 'Prea multe cereri. Reîncearcă peste un minut.' });
    expect(mesajEroare(e)).toBe('Prea multe cereri. Reîncearcă peste un minut.');
  });

  it('când răspunsul e gol, scrie el mesajul pentru 429 și 423', () => {
    expect(mesajEroare(eroare(429, null))).toBe('Ai trimis prea multe cereri. Așteaptă un minut, apoi încearcă din nou.');
    expect(mesajEroare(eroare(423, null))).toMatch(/^Contul este blocat temporar/);
  });

  it('server indisponibil', () => {
    const text = 'Serverul nu răspunde. Încearcă din nou peste câteva momente.';
    expect(mesajEroare(eroare(0, null))).toBe(text);
    expect(mesajEroare(eroare(500, { detail: 'A apărut o eroare pe server.' }))).toBe(text);
    expect(mesajEroare(eroare(503, null))).toBe(text);
  });

  it('altă eroare fără mesaj rămâne generică', () => {
    expect(mesajEroare(eroare(400, null))).toBe(generic);
    expect(mesajEroare(eroare(403, 'text simplu'))).toBe(generic);
  });

  it('primește și valori care nu sunt răspunsuri HTTP', () => {
    expect(mesajEroare(undefined)).toBe(generic);
    expect(mesajEroare(new Error('rețea'))).toBe(generic);
  });
});

describe('mesajDeLaServer', () => {
  it('întoarce null fără corp sau cu text gol', () => {
    expect(mesajDeLaServer(eroare(400, null))).toBeNull();
    expect(mesajDeLaServer(eroare(400, { detail: '   ', title: '' }))).toBeNull();
    expect(mesajDeLaServer(eroare(400, { detail: 42 }))).toBeNull();
  });

  it('curăță spațiile de la capete', () => {
    expect(mesajDeLaServer(eroare(400, { detail: '  Motivul este obligatoriu. ' }))).toBe('Motivul este obligatoriu.');
  });

  it('ia prima eroare de pe câmpuri când detail lipsește', () => {
    const e = eroare(400, { errors: { Nume: ['Numele poate avea cel mult 60 de caractere.'], Prenume: ['Alt mesaj'] } });
    expect(mesajDeLaServer(e)).toBe('Numele poate avea cel mult 60 de caractere.');
  });
});

describe('eroriPeCampuri', () => {
  it('trece câmpurile din PascalCase în camelCase', () => {
    const e = eroare(400, { errors: { Titlu: ['prea lung'], OrasId: ['obligatoriu'] } });
    expect(eroriPeCampuri(e)).toEqual({ titlu: ['prea lung'], orasId: ['obligatoriu'] });
  });

  it('întoarce un obiect gol fără erori sau fără răspuns HTTP', () => {
    expect(eroriPeCampuri(eroare(409, { detail: 'conflict' }))).toEqual({});
    expect(eroriPeCampuri(eroare(400, null))).toEqual({});
    expect(eroriPeCampuri(new Error('x'))).toEqual({});
  });
});
