import { FormControl, Validators } from '@angular/forms';
import { describe, expect, it } from 'vitest';
import { LUNGIME_MAXIMA_PAROLA, REGULI_PAROLA, parolaValida } from './reguli-parola';

// aceleași cinci reguli ca pe server (Identity, în DependencyInjection.cs)
describe('REGULI_PAROLA', () => {
  it('sunt cele cinci reguli din politica serverului', () => {
    expect(REGULI_PAROLA.map(r => r.text)).toEqual([
      'cel puțin 8 caractere',
      'o literă mică',
      'o literă mare',
      'o cifră',
      'un caracter special (ex. !, ?, #)'
    ]);
  });

  it('acceptă o parolă cu cel puțin 8 caractere, cifră, literă mare, literă mică și semn de punctuație', () => {
    const parola = 'Verde^{2026}padure';
    expect(REGULI_PAROLA.every(r => r.test(parola))).toBe(true);
    expect(parolaValida(new FormControl(parola))).toBeNull();
  });

  it.each([
    ['prea scurtă (7 caractere)', 'Verd1!a'],
    ['fără literă mare', 'verde1!padure'],
    ['fără literă mică', 'VERDE1!PADURE'],
    ['fără cifră', 'Verde!padure'],
    ['fără caracter special', 'Verde2026padure'],
    ['goală', '']
  ])('respinge parola %s', (_motiv, parola) => {
    expect(parolaValida(new FormControl(parola))).toEqual({ reguliParola: true });
  });

  it('privește valoarea lipsă ca parolă goală', () => {
    expect(parolaValida(new FormControl(null))).toEqual({ reguliParola: true });
  });

  it('numără ca și serverul: lungimea în caractere, literele doar ASCII', () => {
    // o literă cu diacritică nu e literă mare, dar e „caracter special” (nu e literă și nici cifră ASCII)
    expect(REGULI_PAROLA[2].test('parolă1')).toBe(false);
    expect(REGULI_PAROLA[4].test('Parola1ă')).toBe(true);
  });
});

// limita de lungime de la cererea de coordonator și de la schimbarea parolei (SEC-14)
describe('LUNGIME_MAXIMA_PAROLA', () => {
  function laLimita(n: number): FormControl<string> {
    return new FormControl('A1!' + 'a'.repeat(n - 3), {
      nonNullable: true,
      validators: [Validators.required, Validators.maxLength(LUNGIME_MAXIMA_PAROLA), parolaValida]
    });
  }

  it('e 128, ca pe server', () => {
    expect(LUNGIME_MAXIMA_PAROLA).toBe(128);
  });

  it('o parolă exact de lungimea maximă trece de limită și de toate regulile', () => {
    const parola = laLimita(LUNGIME_MAXIMA_PAROLA);
    expect(parola.errors).toBeNull();
  });

  it('o parolă cu un caracter peste limită e refuzată pentru lungime', () => {
    const parola = laLimita(LUNGIME_MAXIMA_PAROLA + 1);
    expect(parola.errors).toEqual({ maxlength: { requiredLength: 128, actualLength: 129 } });
  });
});
