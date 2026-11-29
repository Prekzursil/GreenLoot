import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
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
        auth.iesire();
        if (!pagina.startsWith('/autentificare') && !pagina.startsWith('/inregistrare')) {
          router.navigate(['/autentificare'], { queryParams: { returnUrl: pagina } });
        }
      }
      return throwError(() => e);
    })
  );
};
