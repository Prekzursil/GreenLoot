import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { mesajConfirmareRetragere, mesajRetragere } from './retragere';

const ORA = 3_600_000;
const ACUM = new Date('2026-12-16T12:00:00.000Z').getTime();

const simplu = 'Sigur te retragi?';

describe('mesajConfirmareRetragere', () => {
  beforeEach(() => {
    vi.useFakeTimers();
    vi.setSystemTime(ACUM);
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('întreabă simplu când acțiunea e la mai mult de 24 de ore', () => {
    const inceput = new Date(ACUM + 25 * ORA).toISOString();
    expect(mesajConfirmareRetragere(inceput)).toBe(simplu);
  });

  it('la exact 24 de ore încă e o retragere la timp', () => {
    const inceput = new Date(ACUM + 24 * ORA).toISOString();
    expect(mesajConfirmareRetragere(inceput)).toBe(simplu);
  });

  it('avertizează despre fiabilitate când acțiunea începe în mai puțin de 24 de ore', () => {
    const inceput = new Date(ACUM + 23 * ORA).toISOString();
    const mesaj = mesajConfirmareRetragere(inceput);
    expect(mesaj).not.toBe(simplu);
    expect(mesaj).toContain('mai puțin de 24 de ore');
    expect(mesaj).toContain('indicele tău de fiabilitate');
    expect(mesaj.endsWith('Sigur te retragi?')).toBe(true);
  });

  it('tratează la fel o acțiune care a și început', () => {
    const inceput = new Date(ACUM - ORA).toISOString();
    expect(mesajConfirmareRetragere(inceput)).toContain('mai puțin de 24 de ore');
  });
});

describe('mesajRetragere', () => {
  it('confirmă simplu o retragere la timp', () => {
    expect(mesajRetragere(false)).toBe('Te-ai retras de la acțiune.');
    expect(mesajRetragere(undefined)).toBe('Te-ai retras de la acțiune.');
  });

  it('spune că retragerea e târzie și contează la fiabilitate (scenariul 6, excepția 2b)', () => {
    const mesaj = mesajRetragere(true);
    expect(mesaj.startsWith('Te-ai retras de la acțiune.')).toBe(true);
    expect(mesaj).toContain('târzie');
    expect(mesaj).toContain('24 de ore');
    expect(mesaj).toContain('fiabilitate');
  });
});
