import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { AuthService } from './auth.service';

// Trimite token-ul la fiecare cerere către API și tratează sesiunea expirată (401)
// La /api/auth un 401 înseamnă doar date de login greșite, deci acolo nu se face redirecționare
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
        // token expirat sau lipsă: utilizatorul se autentifică și revine la pagina curentă;
        // pe paginile de autentificare nu se redirecționează din nou, ca returnUrl să nu fie înlocuit
        const pagina = router.url;
        auth.iesire();
        if (!pagina.startsWith('/autentificare') && !pagina.startsWith('/inregistrare')) {
          router.navigate(['/autentificare'], { queryParams: { returnUrl: pagina } });
        }
      }
      return throwError(() => e);
    })
  );
};
