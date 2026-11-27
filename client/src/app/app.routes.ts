import { Routes } from '@angular/router';
import { rolGuard } from './core/auth/role.guard';

// Toate rutele aplicației. Fiecare ecran are componenta lui în features/.
// Colegii completează doar fișierele componentelor lor; aici nu mai e nevoie de modificări,
// în afară de gărzile pe roluri (Cezar).
export const routes: Routes = [
  {
    path: '',
    title: 'Acțiuni – GreenLoot',
    loadComponent: () =>
      import('./features/actiuni/lista-actiuni/lista-actiuni').then(m => m.ListaActiuni)
  },
  {
    // link direct al unei acțiuni, ex. /a/ecologizare-parcul-tineretului-1411 (W03, accesibil fără cont)
    path: 'a/:slug',
    title: 'Detalii acțiune – GreenLoot',
    loadComponent: () =>
      import('./features/actiuni/detalii-actiune/detalii-actiune').then(m => m.DetaliiActiune)
  },
  {
    path: 'autentificare',
    title: 'Autentificare – GreenLoot',
    loadComponent: () =>
      import('./features/auth/autentificare/autentificare').then(m => m.Autentificare)
  },
  {
    path: 'inregistrare',
    title: 'Cont nou – GreenLoot',
    loadComponent: () =>
      import('./features/auth/inregistrare/inregistrare').then(m => m.Inregistrare)
  },
  {
    // doar pentru voluntari; fără cont se deschide autentificarea, cu revenire aici
    path: 'actiunile-mele',
    canActivate: [rolGuard('VOLUNTAR')],
    title: 'Acțiunile mele – GreenLoot',
    loadComponent: () =>
      import('./features/actiunile-mele/actiunile-mele').then(m => m.ActiunileMele)
  },
  {
    // doar pentru voluntari; fără cont se deschide autentificarea, cu revenire aici
    path: 'containerul-meu',
    canActivate: [rolGuard('VOLUNTAR')],
    title: 'Containerul meu – GreenLoot',
    loadComponent: () =>
      import('./features/containerul-meu/containerul-meu').then(m => m.ContainerulMeu)
  },
  { path: '**', redirectTo: '' }
];
