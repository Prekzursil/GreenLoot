import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { CoordonatorApreciat } from '../models/coordonator-apreciat';
import { CoordonatoriApreciatiService } from './coordonatori-apreciati.service';

describe('CoordonatoriApreciatiService', () => {
  let service: CoordonatoriApreciatiService;
  let http: HttpTestingController;

  const andrei: CoordonatorApreciat = {
    nume: 'Stan',
    prenume: 'Andrei',
    institutie: 'Sibiu Verde',
    rang: 'PAZITOR',
    scor: 85,
    oras: 'Sibiu'
  };

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(CoordonatoriApreciatiService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  it('citește lista de la /api/coordonatori-apreciati', () => {
    let primit: CoordonatorApreciat[] | undefined;

    service.apreciati().subscribe(l => (primit = l));

    http.expectOne({ method: 'GET', url: '/api/coordonatori-apreciati' }).flush([andrei]);

    expect(primit).toEqual([andrei]);
  });

  it('când în regiunea voluntarului nu e niciunul, lista primită e goală', () => {
    let primit: CoordonatorApreciat[] | undefined;

    service.apreciati().subscribe(l => (primit = l));

    http.expectOne({ method: 'GET', url: '/api/coordonatori-apreciati' }).flush([]);

    expect(primit).toEqual([]);
  });
});
