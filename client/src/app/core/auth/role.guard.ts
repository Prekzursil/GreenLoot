import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { Rol } from '../models/auth';
import { AuthService } from './auth.service';

// Gardă de rută după rol, ex. canActivate: [rolGuard('VOLUNTAR')] sau rolGuard('COORDONATOR', 'ADMIN')
// Fără cont: pagina de autentificare, cu revenire la pagina cerută. Alt rol: lista acțiunilor
export function rolGuard(...roluri: Rol[]): CanActivateFn {
  return (_ruta, stare) => {
    const auth = inject(AuthService);
    const router = inject(Router);

    if (!auth.esteLogat()) {
      return router.createUrlTree(['/autentificare'], { queryParams: { returnUrl: stare.url } });
    }

    const rol = auth.rol();
    return rol && roluri.includes(rol) ? true : router.createUrlTree(['/']);
  };
}
