import { ApplicationConfig, LOCALE_ID, provideBrowserGlobalErrorListeners } from '@angular/core';
import { registerLocaleData } from '@angular/common';
import localeRo from '@angular/common/locales/ro';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { provideHttpClient, withFetch } from '@angular/common/http';
import { provideNativeDateAdapter, MAT_DATE_LOCALE } from '@angular/material/core';
import { MatPaginatorIntl } from '@angular/material/paginator';
import { routes } from './app.routes';
import { PaginatorRo } from './core/util/paginator-ro';

// datele și numerele se afișează în română (ex. „sâmbătă, 12 decembrie 2026”)
registerLocaleData(localeRo);

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    // withComponentInputBinding: parametrii din rută și din URL (?regiune=1) ajung direct ca input în componentă
    provideRouter(routes, withComponentInputBinding()),
    // HttpClient pentru apelurile la /api
    // TODO (Cezar): withInterceptors([authInterceptor]) pentru token
    provideHttpClient(withFetch()),
    { provide: LOCALE_ID, useValue: 'ro' },
    // calendarul din filtre
    provideNativeDateAdapter(),
    { provide: MAT_DATE_LOCALE, useValue: 'ro-RO' },
    // paginarea în română
    { provide: MatPaginatorIntl, useClass: PaginatorRo }
  ]
};
