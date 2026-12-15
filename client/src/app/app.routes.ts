import { Routes } from '@angular/router';
import { rolGuard } from './core/auth/role.guard';

export const routes: Routes = [
  {
    path: '',
    title: 'Acțiuni – GreenLoot',
    loadComponent: () =>
      import('./features/actiuni/lista-actiuni/lista-actiuni').then(m => m.ListaActiuni)
  },
  {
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
    path: 'cerere-coordonator',
    title: 'Cerere cont de coordonator – GreenLoot',
    loadComponent: () =>
      import('./features/auth/cerere-coordonator/cerere-coordonator').then(m => m.CerereCoordonator)
  },
  {
    path: 'cont',
    canActivate: [rolGuard('VOLUNTAR', 'COORDONATOR', 'ADMIN')],
    title: 'Contul meu – GreenLoot',
    loadComponent: () =>
      import('./features/contul-meu/contul-meu').then(m => m.ContulMeu)
  },
  {
    path: 'actiunile-mele',
    canActivate: [rolGuard('VOLUNTAR')],
    title: 'Acțiunile mele – GreenLoot',
    loadComponent: () =>
      import('./features/actiunile-mele/actiunile-mele').then(m => m.ActiunileMele)
  },
  {
    path: 'istoric',
    canActivate: [rolGuard('VOLUNTAR')],
    title: 'Istoricul meu – GreenLoot',
    loadComponent: () =>
      import('./features/istoric/istoric').then(m => m.Istoric)
  },
  {
    path: 'containerul-meu',
    canActivate: [rolGuard('VOLUNTAR')],
    title: 'Containerul meu – GreenLoot',
    loadComponent: () =>
      import('./features/containerul-meu/containerul-meu').then(m => m.ContainerulMeu)
  },
  {
    path: 'harta',
    canActivate: [rolGuard('VOLUNTAR')],
    title: 'Harta – GreenLoot',
    loadComponent: () =>
      import('./features/harta/harta-regiuni').then(m => m.HartaRegiuni)
  },
  {
    path: 'clasamente',
    canActivate: [rolGuard('VOLUNTAR')],
    title: 'Clasamente – GreenLoot',
    loadComponent: () =>
      import('./features/clasamente/clasamente').then(m => m.Clasamente)
  },
  {
    path: 'coordonator/actiune/noua',
    canActivate: [rolGuard('COORDONATOR')],
    title: 'Propune o acțiune – GreenLoot',
    loadComponent: () =>
      import('./features/coordonator/actiune-formular/actiune-formular').then(m => m.ActiuneFormularPagina)
  },
  {
    path: 'coordonator/actiune/:id/modifica',
    canActivate: [rolGuard('COORDONATOR')],
    title: 'Modifică acțiunea – GreenLoot',
    loadComponent: () =>
      import('./features/coordonator/actiune-formular/actiune-formular').then(m => m.ActiuneFormularPagina)
  },
  {
    path: 'coordonator/validare/:id',
    canActivate: [rolGuard('COORDONATOR', 'ADMIN')],
    title: 'Validare acțiune – GreenLoot',
    loadComponent: () =>
      import('./features/coordonator/validare/validare').then(m => m.ValidareActiune)
  },
  {
    path: 'coordonator',
    canActivate: [rolGuard('COORDONATOR')],
    title: 'Panoul meu – GreenLoot',
    loadComponent: () =>
      import('./features/coordonator/panou/panou').then(m => m.PanouCoordonator)
  },
  {
    path: 'admin/moderare',
    canActivate: [rolGuard('ADMIN')],
    title: 'Moderare – GreenLoot',
    loadComponent: () =>
      import('./features/admin/moderare/moderare').then(m => m.Moderare)
  },
  { path: '**', redirectTo: '' }
];
