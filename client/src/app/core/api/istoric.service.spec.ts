import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { IstoricService } from './istoric.service';

describe('IstoricService.exportCsv', () => {
  let service: IstoricService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(IstoricService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  it('cere fișierul de la /api/eu/istoric/export și îl primește întreg, ca blob', () => {
    const csv = new Blob(['Acțiune;Oraș\r\n'], { type: 'text/csv' });
    let primit: Blob | undefined;

    service.exportCsv().subscribe(b => (primit = b));

    const cerere = http.expectOne({ method: 'GET', url: '/api/eu/istoric/export' });
    // un răspuns binary: altfel clientul ar încerca să citească fișierul ca JSON
    expect(cerere.request.responseType).toBe('blob');
    cerere.flush(csv);

    expect(primit).toBe(csv);
  });
});
