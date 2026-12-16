import { describe, expect, it } from 'vitest';
import { cuNumar, numar } from './numerale';

describe('numar', () => {
  it('scrie numerele întregi fără zecimale', () => {
    expect(numar(0)).toBe('0');
    expect(numar(7)).toBe('7');
  });

  it('rotunjește la întreg', () => {
    expect(numar(12.4)).toBe('12');
    expect(numar(12.6)).toBe('13');
  });

  it('grupează miile (formatul românesc, cu separator)', () => {
    // separatorul exact îl alege locale-ul (punct sau spațiu); cifrele trebuie să rămână aceleași
    expect(numar(1234567).replace(/\D/g, '')).toBe('1234567');
    expect(numar(1234567)).not.toBe('1234567');
  });
});

describe('cuNumar', () => {
  it('folosește singularul doar la 1', () => {
    expect(cuNumar(1, 'acțiune', 'acțiuni')).toBe('1 acțiune');
    expect(cuNumar(1, 'sticlă', 'sticle')).toBe('1 sticlă');
  });

  it('folosește pluralul fără „de” între 2 și 19', () => {
    expect(cuNumar(2, 'acțiune', 'acțiuni')).toBe('2 acțiuni');
    expect(cuNumar(5, 'acțiune', 'acțiuni')).toBe('5 acțiuni');
    expect(cuNumar(19, 'acțiune', 'acțiuni')).toBe('19 acțiuni');
  });

  it('pune „de” la 20, la sute și la zecile rotunde', () => {
    expect(cuNumar(20, 'acțiune', 'acțiuni')).toBe('20 de acțiuni');
    expect(cuNumar(30, 'sticlă', 'sticle')).toBe('30 de sticle');
    expect(cuNumar(100, 'acțiune', 'acțiuni')).toBe('100 de acțiuni');
    expect(cuNumar(120, 'acțiune', 'acțiuni')).toBe('120 de acțiuni');
  });

  it('fără „de” la 101 și la numerele care nu se termină în 00', () => {
    expect(cuNumar(101, 'acțiune', 'acțiuni')).toBe('101 acțiuni');
    expect(cuNumar(112, 'acțiune', 'acțiuni')).toBe('112 acțiuni');
  });

  it('la zero folosește pluralul, fără „de”', () => {
    expect(cuNumar(0, 'acțiune', 'acțiuni')).toBe('0 acțiuni');
  });
});
