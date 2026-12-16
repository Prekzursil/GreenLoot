import { ApplicationConfig, LOCALE_ID, provideBrowserGlobalErrorListeners } from '@angular/core';
import { registerLocaleData } from '@angular/common';
import localeRo from '@angular/common/locales/ro';
import { provideRouter, withComponentInputBinding } from '@angular/router';
import { provideHttpClient, withFetch, withInterceptors } from '@angular/common/http';
import { routes } from './app.routes';
import { authInterceptor } from './core/auth/auth.interceptor';

registerLocaleData(localeRo);

// Textele paginatorului (PaginatorRo), adaptorul de date și limbajul calendarului se oferă în
// ListaActiuni, singurul ecran care le folosește, ca formularul, lista derulantă și celelalte
// componente de care depind paginatorul și selectorul de date să nu fie încărcate la deschiderea
// oricărei pagini.
export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes, withComponentInputBinding()),
    provideHttpClient(withFetch(), withInterceptors([authInterceptor])),
    { provide: LOCALE_ID, useValue: 'ro' }
  ]
};
