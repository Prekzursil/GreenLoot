import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { AuthService } from './auth.service';
import { NotificariService } from '../api/notificari.service';
import { Notificare } from '../models/notificare';

const CHEIE_SESIUNE = 'greenloot.sesiune';

function notificare(id: number): Notificare {
  return { id, tip: 'ANUNT', mesaj: 'Anunț la acțiunea „X”: Salut', link: '/a/x', citita: false, creataLa: '2026-12-16T10:00:00Z' };
}

function sesiuneValabila() {
  return {
    token: 'token-de-test',
    expiraLa: new Date(Date.now() + 3_600_000).toISOString(),
    utilizator: { id: 'u1', email: 'ana@example.test', nume: 'Popescu', prenume: 'Ana', rol: 'VOLUNTAR' }
  };
}

// CR-5.3: toate căile de logout trec prin aceeași funcție și șterg toată starea sesiunii
describe('AuthService.iesire', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    localStorage.removeItem(CHEIE_SESIUNE);
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  it('șterge tokenul, utilizatorul și notificările, ca butonul „Ieșire”', () => {
    const auth = TestBed.inject(AuthService);
    const notificari = TestBed.inject(NotificariService);

    auth.autentificare({ email: 'ana@example.test', parola: 'o parolă' }).subscribe();
    http.expectOne({ method: 'POST', url: '/api/auth/autentificare' }).flush(sesiuneValabila());

    expect(auth.esteLogat()).toBe(true);
    expect(localStorage.getItem(CHEIE_SESIUNE)).not.toBeNull();
    notificari.necitite.set(4);
    notificari.elemente.set([notificare(1), notificare(2)]);

    auth.iesire();

    expect(auth.esteLogat()).toBe(false);
    expect(auth.utilizator()).toBeNull();
    expect(auth.token()).toBeNull();
    expect(localStorage.getItem(CHEIE_SESIUNE)).toBeNull();
    expect(notificari.necitite()).toBe(0);
    expect(notificari.elemente()).toEqual([]);
  });

  it('merge la fel și fără o sesiune activă (deconectarea pasivă după un 401)', () => {
    const auth = TestBed.inject(AuthService);
    const notificari = TestBed.inject(NotificariService);
    notificari.necitite.set(2);

    auth.iesire();

    expect(auth.esteLogat()).toBe(false);
    expect(notificari.necitite()).toBe(0);
  });

  it('șterge și anunțul de reautentificare după o autentificare reușită', () => {
    const auth = TestBed.inject(AuthService);
    auth.anuntReautentificare.set('Sesiunea a expirat. Autentifică-te din nou.');

    auth.autentificare({ email: 'ana@example.test', parola: 'o parolă' }).subscribe();
    http.expectOne({ method: 'POST', url: '/api/auth/autentificare' }).flush(sesiuneValabila());

    expect(auth.anuntReautentificare()).toBeNull();
    auth.iesire();
  });
});

describe('NotificariService', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  it('un răspuns cerut înainte de logout nu mai umple clopoțelul', () => {
    const notificari = TestBed.inject(NotificariService);
    const auth = TestBed.inject(AuthService);

    notificari.incarca().subscribe();
    auth.iesire();
    http.expectOne(r => r.url === '/api/eu/notificari').flush({ necitite: 3, elemente: [notificare(1)] });

    expect(notificari.necitite()).toBe(0);
    expect(notificari.elemente()).toEqual([]);
  });

  it('un răspuns cerut după logout populează clopoțelul în mod normal', () => {
    const notificari = TestBed.inject(NotificariService);

    notificari.incarca().subscribe();
    http.expectOne(r => r.url === '/api/eu/notificari').flush({ necitite: 3, elemente: [notificare(1)] });

    expect(notificari.necitite()).toBe(3);
    expect(notificari.elemente()).toHaveLength(1);
  });

  it('marchează o notificare ca citită și scade numărul de necitite o singură dată', () => {
    const notificari = TestBed.inject(NotificariService);
    notificari.necitite.set(2);
    notificari.elemente.set([notificare(1), notificare(2)]);

    notificari.marcheazaCitita(notificari.elemente()[0]).subscribe();
    http.expectOne({ method: 'POST', url: '/api/eu/notificari/1/citita' }).flush(null);

    expect(notificari.necitite()).toBe(1);
    expect(notificari.elemente()[0].citita).toBe(true);
  });
});
