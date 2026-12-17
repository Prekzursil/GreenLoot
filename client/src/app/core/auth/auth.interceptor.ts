import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { mesajDeLaServer } from '../util/erori-api';
import { AuthService } from './auth.service';

export const authInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith('/api/')) {
    return next(req);
  }

  const auth = inject(AuthService);
  const router = inject(Router);

  const token = auth.token();
  const cerere = token ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } }) : req;

  return next(cerere).pipe(
    catchError((e: unknown) => {
      if (e instanceof HttpErrorResponse && e.status === 401 && !req.url.startsWith('/api/auth/')) {
        const pagina = router.url;
        // aceeași funcție ca la butonul „Ieșire”: șterge tokenul, utilizatorul și notificările
        auth.iesire();
        if (!pagina.startsWith('/autentificare') && !pagina.startsWith('/inregistrare')) {
          // ecranul de autentificare arată o singură dată de ce s-a ajuns aici: sesiunea a expirat
          // sau contul s-a schimbat, după mesajul serverului când există (starea contului la 401)
          auth.anuntReautentificare.set(mesajDeLaServer(e) ?? 'Sesiunea a expirat. Autentifică-te din nou.');
          router.navigate(['/autentificare'], { queryParams: { returnUrl: pagina } });
        }
      }
      return throwError(() => e);
    })
  );
};
