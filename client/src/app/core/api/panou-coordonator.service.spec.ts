import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { mesajEroare } from '../util/erori-api';
import { PanouCoordonatorService } from './panou-coordonator.service';

describe('PanouCoordonatorService.anunta', () => {
  let service: PanouCoordonatorService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(PanouCoordonatorService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  it('trimite POST /api/actiuni/{id}/anunt cu mesajul și întoarce câți voluntari au fost notificați', () => {
    let primit: number | undefined;

    service.anunta('7b1f0c2e-1111-4222-8333-444455556666', 'Ne vedem sâmbătă la 10!').subscribe(r => {
      primit = r.notificari;
    });

    const cerere = http.expectOne({
      method: 'POST',
      url: '/api/actiuni/7b1f0c2e-1111-4222-8333-444455556666/anunt'
    });
    expect(cerere.request.body).toEqual({ mesaj: 'Ne vedem sâmbătă la 10!' });
    cerere.flush({ notificari: 7 });

    expect(primit).toBe(7);
  });

  it('propagă eroarea serverului (acțiune neaprobată), cu mesajul ei', () => {
    const text = 'Anunțurile se trimit doar la o acțiune aprobată.';
    let eroare: unknown;

    service.anunta('x', 'Salut').subscribe({ error: e => (eroare = e) });

    http
      .expectOne({ method: 'POST', url: '/api/actiuni/x/anunt' })
      .flush({ status: 409, title: text, detail: text }, { status: 409, statusText: 'Conflict' });

    expect(mesajEroare(eroare)).toBe(text);
  });

  it('trimite mesajul așa cum i se dă; curățirea spațiilor o face dialogul', () => {
    service.anunta('y', '  text curățat  ').subscribe();

    const cerere = http.expectOne({ method: 'POST', url: '/api/actiuni/y/anunt' });
    expect(cerere.request.body).toEqual({ mesaj: '  text curățat  ' });
    cerere.flush({ notificari: 1 });
  });
});
