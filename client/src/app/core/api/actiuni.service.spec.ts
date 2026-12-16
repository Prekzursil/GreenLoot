import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { FiltreActiuni } from '../models/actiune';
import { ActiuniService } from './actiuni.service';

// Filtrele listei de acțiuni (CF-V02), așa cum ajung la server: regiunea, orașul, perioada și, de acum,
// materialul și „doar cu locuri libere”. Lista și harta trimit aceleași filtre.
describe('ActiuniService: filtrele listei de acțiuni', () => {
  let service: ActiuniService;
  let http: HttpTestingController;

  const baza: FiltreActiuni = { pagina: 1, dimensiunePagina: 6 };

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(ActiuniService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  it('lista trimite materialul după id și locurile libere ca true, împreună cu celelalte filtre', () => {
    service
      .lista({ ...baza, orasId: 1, dataDe: '2026-12-01', material: 3, doarLocuriLibere: true })
      .subscribe();

    http.expectOne({
      method: 'GET',
      url: '/api/actiuni?pagina=1&dimensiunePagina=6&orasId=1&dataDe=2026-12-01&material=3&doarLocuriLibere=true'
    }).flush({ elemente: [], total: 0, pagina: 1, dimensiunePagina: 6 });
  });

  it('fără cele două filtre cererea nu le poartă (locurile libere false nu se trimit)', () => {
    service.lista({ ...baza, doarLocuriLibere: false }).subscribe();

    http
      .expectOne({ method: 'GET', url: '/api/actiuni?pagina=1&dimensiunePagina=6' })
      .flush({ elemente: [], total: 0, pagina: 1, dimensiunePagina: 6 });
  });

  it('harta trimite aceleași filtre, fără paginare', () => {
    service.harta({ ...baza, regiuneId: 2, material: 5, doarLocuriLibere: true }).subscribe();

    http.expectOne({ method: 'GET', url: '/api/harta/actiuni?regiuneId=2&material=5&doarLocuriLibere=true' }).flush({
      elemente: [],
      total: 0
    });
  });
});
