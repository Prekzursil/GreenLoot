import { Component, computed, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { BreakpointObserver } from '@angular/cdk/layout';
import { toSignal } from '@angular/core/rxjs-interop';
import { map } from 'rxjs';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatSidenavModule } from '@angular/material/sidenav';
import { MatListModule } from '@angular/material/list';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { IstoricNavigare } from './core/util/istoric-navigare';
import { AuthService } from './core/auth/auth.service';
import { Rol } from './core/models/auth';

interface LinkMeniu {
  eticheta: string;
  ruta: string;
  icon: string;
  // rolurile care văd linkul; fără roluri, linkul e vizibil pentru toți (inclusiv fără cont)
  roluri?: Rol[];
}

// Componenta principală: bara de sus, meniul lateral (pe telefon) și locul unde se afișează ecranele.
@Component({
  selector: 'app-root',
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    MatToolbarModule,
    MatSidenavModule,
    MatListModule,
    MatIconModule,
    MatButtonModule
  ],
  templateUrl: './app.html',
  styleUrl: './app.scss'
})
export class App {
  private readonly breakpoints = inject(BreakpointObserver);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  // pornit odată cu aplicația, ca să știe dacă „Înapoi” poate folosi istoricul
  private readonly istoric = inject(IstoricNavigare);

  // true când fereastra e îngustă (telefon sau tab micșorat): meniul se mută în panoul lateral
  protected readonly peTelefon = toSignal(
    this.breakpoints.observe('(max-width: 719.98px)').pipe(map(r => r.matches)),
    { initialValue: false }
  );

  // utilizatorul logat (null dacă nu e nimeni logat): numele și butonul 'Ieșire' în locul lui 'Autentificare'
  protected readonly utilizator = this.auth.utilizator;

  // ecranele voluntarului sunt doar pentru VOLUNTAR; ecranele coordonatorului și ale administratorului
  // (W07, W10) se adaugă aici în Sprint 2
  private readonly toateLinkurile: LinkMeniu[] = [
    { eticheta: 'Acțiuni', ruta: '/', icon: 'search' },
    { eticheta: 'Acțiunile mele', ruta: '/actiunile-mele', icon: 'event', roluri: ['VOLUNTAR'] },
    { eticheta: 'Containerul meu', ruta: '/containerul-meu', icon: 'recycling', roluri: ['VOLUNTAR'] }
  ];

  // linkurile afișate, după rolul utilizatorului logat
  protected readonly linkuri = computed(() => {
    const rol = this.auth.rol();
    return this.toateLinkurile.filter(l => !l.roluri || (rol !== null && l.roluri.includes(rol)));
  });

  // logout: se revine la lista acțiunilor (pagina curentă poate fi doar pentru utilizatori logați)
  protected iesire(): void {
    this.auth.iesire();
    this.router.navigateByUrl('/');
  }
}
