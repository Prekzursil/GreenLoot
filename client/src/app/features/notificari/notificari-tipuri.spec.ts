import { describe, expect, it } from 'vitest';
import { etichetaNotificare, iconitaNotificare, linkNotificare } from './notificari-tipuri';

// toate valorile din GreenLoot.Domain/Enums/TipuriNotificare.cs (server), în ordinea din fișier
const TIPURI_SERVER = [
  'PUNCTE_ACORDATE',
  'INSIGNA_OBTINUTA',
  'RECUNOASTERE_PRIMITA',
  'PARTICIPARE_VALIDATA',
  'RANG_SCHIMBAT',
  'INSCRIERE_CONFIRMATA',
  'ACTIUNE_APROBATA',
  'ACTIUNE_RESPINSA',
  'ACTIUNE_VALIDATA',
  'ACTIUNE_DESFASURATA',
  'ACTIUNE_NEVALIDATA',
  'ACTIUNE_ANULATA',
  'ACTIUNE_MODIFICATA',
  'REAMINTIRE_ACTIUNE',
  'CERERE_APROBATA',
  'CERERE_RESPINSA',
  'ANUNT'
];

describe('notificari-tipuri', () => {
  it('cunoaște cele 17 tipuri ale serverului', () => {
    expect(TIPURI_SERVER).toHaveLength(17);
    expect(new Set(TIPURI_SERVER).size).toBe(17);
  });
  it('are iconiță și etichetă pentru fiecare tip trimis de server', () => {
    for (const tip of TIPURI_SERVER) {
      expect(iconitaNotificare(tip), tip).not.toBe('notifications');
      expect(etichetaNotificare(tip), tip).not.toBe('Notificare');
      expect(etichetaNotificare(tip).trim().length, tip).toBeGreaterThan(3);
    }
  });

  it('dă fiecărui tip o altfel de aspect decât cel general', () => {
    const generale = iconitaNotificare('TIP_NECUNOSCUT');
    const iconite = new Set(TIPURI_SERVER.map(iconitaNotificare));
    expect(iconite.has(generale)).toBe(false);
  });

  it('arată ceva și pentru un tip necunoscut, fără să cadă', () => {
    expect(iconitaNotificare('TIP_NOU_PE_SERVER')).toBe('notifications');
    expect(etichetaNotificare('TIP_NOU_PE_SERVER')).toBe('Notificare');
    expect(iconitaNotificare('')).toBe('notifications');
  });

  it('folosește doar nume de simboluri (litere mici și subliniere)', () => {
    for (const tip of TIPURI_SERVER) {
      expect(iconitaNotificare(tip), tip).toMatch(/^[a-z0-9_]+$/);
    }
  });
});

describe('linkNotificare', () => {
  it('acceptă doar rutele din aplicație', () => {
    expect(linkNotificare('/a/ecologizare-parcul-tineretului')).toBe('/a/ecologizare-parcul-tineretului');
    expect(linkNotificare('/coordonator')).toBe('/coordonator');
    expect(linkNotificare('/containerul-meu')).toBe('/containerul-meu');
  });

  it('refuză lipsa linkului, adresele externe și cele relative la protocol', () => {
    expect(linkNotificare(null)).toBeNull();
    expect(linkNotificare('')).toBeNull();
    expect(linkNotificare('https://example.test/a')).toBeNull();
    expect(linkNotificare('//example.test')).toBeNull();
    expect(linkNotificare('javascript:alert(1)')).toBeNull();
  });
});
