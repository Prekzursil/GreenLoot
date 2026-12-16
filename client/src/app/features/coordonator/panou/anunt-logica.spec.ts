import { FormControl } from '@angular/forms';
import { describe, expect, it } from 'vitest';
import {
  LUNGIME_MAXIMA_ANUNT,
  VALIDARI_ANUNT,
  anuntObligatoriu,
  mesajAnuntTrimis,
  textInscrisi
} from './anunt-logica';

function erori(text: string) {
  return new FormControl(text, { nonNullable: true, validators: VALIDARI_ANUNT }).errors;
}

describe('anuntObligatoriu', () => {
  it('acceptă un mesaj cu text', () => {
    expect(anuntObligatoriu(new FormControl('Ne vedem la 10!'))).toBeNull();
    expect(anuntObligatoriu(new FormControl('  Salut  '))).toBeNull();
  });

  it('refuză mesajul gol sau format doar din spații, ca pe server', () => {
    expect(anuntObligatoriu(new FormControl(''))).toEqual({ required: true });
    expect(anuntObligatoriu(new FormControl('   \n '))).toEqual({ required: true });
    expect(anuntObligatoriu(new FormControl(null))).toEqual({ required: true });
  });
});

describe('VALIDARI_ANUNT', () => {
  it('limita e aceeași ca pe server: 500 de caractere', () => {
    expect(LUNGIME_MAXIMA_ANUNT).toBe(500);
  });

  it('acceptă exact 500 de caractere', () => {
    expect(erori('a'.repeat(500))).toBeNull();
  });

  it('refuză 501 de caractere', () => {
    expect(erori('a'.repeat(501))?.['maxlength']).toEqual({
      requiredLength: 500,
      actualLength: 501
    });
  });
});

describe('mesajAnuntTrimis', () => {
  it('spune că anunțul nu a plecat la nimeni când nu există voluntari înscriși', () => {
    expect(mesajAnuntTrimis(0)).toBe(
      'Anunțul nu a fost trimis: nu există voluntari înscriși la această acțiune.'
    );
  });

  it('folosește singularul la un singur voluntar', () => {
    expect(mesajAnuntTrimis(1)).toBe('Anunțul a ajuns la un voluntar.');
  });

  it('numără voluntarii, cu „de” la zecile rotunde', () => {
    expect(mesajAnuntTrimis(3)).toBe('Anunțul a ajuns la 3 voluntari.');
    expect(mesajAnuntTrimis(12)).toBe('Anunțul a ajuns la 12 voluntari.');
    expect(mesajAnuntTrimis(20)).toBe('Anunțul a ajuns la 20 de voluntari.');
    expect(mesajAnuntTrimis(101)).toBe('Anunțul a ajuns la 101 voluntari.');
  });
});

describe('textInscrisi', () => {
  it('acordă în număr', () => {
    expect(textInscrisi(0)).toBe('0 voluntari înscriși');
    expect(textInscrisi(1)).toBe('1 voluntar înscris');
    expect(textInscrisi(3)).toBe('3 voluntari înscriși');
    expect(textInscrisi(20)).toBe('20 de voluntari înscriși');
  });
});
