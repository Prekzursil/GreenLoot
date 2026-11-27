import { ApplicationConfig, LOCALE_ID, provideBrowserGlobalErrorListeners } from '@angular/core';
import { registerLocaleData } from '@angular/common';
import localeRo from '@angular/common/locales/ro';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { provideHttpClient, withFetch, withInterceptors } from '@angular/common/http';
import { provideNativeDateAdapter, MAT_DATE_LOCALE } from '@angular/material/core';
import { MatPaginatorIntl } from '@angular/material/paginator';
import { routes } from './app.routes';
import { PaginatorRo } from './core/util/paginator-ro';
import { authInterceptor } from './core/auth/auth.interceptor';

// datele și numerele se afișează în română (ex. 'sâmbătă, 12 decembrie 2026')
registerLocaleData(localeRo);

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    // withComponentInputBinding: parametrii din rută și din URL (?regiune=1) ajung direct ca input în componentă
    provideRouter(routes, withComponentInputBinding()),
    // HttpClient pentru apelurile la /api; interceptorul adaugă token-ul utilizatorului logat
    provideHttpClient(withFetch(), withInterceptors([authInterceptor])),
    { provide: LOCALE_ID, useValue: 'ro' },
    // calendarul din filtre
    provideNativeDateAdapter(),
    { provide: MAT_DATE_LOCALE, useValue: 'ro-RO' },
    // paginarea în română
    { provide: MatPaginatorIntl, useClass: PaginatorRo }
  ]
};
