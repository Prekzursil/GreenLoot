import { FormControl } from '@angular/forms';
import { describe, expect, it } from 'vitest';
import { celPutinUnMaterial, mesajSalvareActiune } from './validari-formular';

describe('celPutinUnMaterial', () => {
  it('acceptă când e ales cel puțin un material', () => {
    expect(celPutinUnMaterial(new FormControl([2]))).toBeNull();
    expect(celPutinUnMaterial(new FormControl([1, 3, 5]))).toBeNull();
  });

  it('refuză lista goală', () => {
    expect(celPutinUnMaterial(new FormControl([]))).toEqual({ celPutinUnMaterial: true });
  });

  it('refuză și valorile care nu sunt liste', () => {
    expect(celPutinUnMaterial(new FormControl(null))).toEqual({ celPutinUnMaterial: true });
    expect(celPutinUnMaterial(new FormControl('Plastic'))).toEqual({ celPutinUnMaterial: true });
  });

  it('face formularul invalid când nu e ales niciun material', () => {
    const camp = new FormControl<number[]>([], { nonNullable: true, validators: [celPutinUnMaterial] });
    expect(camp.invalid).toBe(true);
    camp.setValue([4]);
    expect(camp.valid).toBe(true);
    camp.setValue([]);
    expect(camp.hasError('celPutinUnMaterial')).toBe(true);
  });
});

describe('mesajSalvareActiune', () => {
  it('o acțiune nouă, în așteptarea aprobării: trimisă spre aprobare', () => {
    expect(mesajSalvareActiune('PROPUSA', false)).toBe('Acțiunea a fost trimisă spre aprobare.');
  });

  it('o acțiune nouă, publicată direct de „Păzitor al pădurii” (CF-A02): spune că a fost publicată fără moderare', () => {
    const mesaj = mesajSalvareActiune('APROBATA', false);
    expect(mesaj).toBe('Acțiunea a fost publicată direct, fără moderare.');
    expect(mesaj).not.toBe(mesajSalvareActiune('PROPUSA', false));
  });

  it('o modificare: despre modificări, indiferent de starea acțiunii', () => {
    expect(mesajSalvareActiune('APROBATA', true)).toBe('Modificările au fost salvate.');
    expect(mesajSalvareActiune('RESPINSA', true)).toBe('Modificările au fost salvate.');
  });

  it('o modificare care retrimite acțiunea spre aprobare păstrează mesajul vechi', () => {
    expect(mesajSalvareActiune('PROPUSA', true)).toBe('Acțiunea a fost trimisă spre aprobare.');
  });
});
