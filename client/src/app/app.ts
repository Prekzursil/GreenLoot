import { Component, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { BreakpointObserver } from '@angular/cdk/layout';
import { toSignal } from '@angular/core/rxjs-interop';
import { map } from 'rxjs';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatSidenavModule } from '@angular/material/sidenav';
import { MatListModule } from '@angular/material/list';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { IstoricNavigare } from './core/util/istoric-navigare';

interface LinkMeniu {
  eticheta: string;
  ruta: string;
  icon: string;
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

  // pornit odată cu aplicația, ca să știe dacă „Înapoi” poate folosi istoricul
  private readonly istoric = inject(IstoricNavigare);

  // true când fereastra e îngustă (telefon sau tab micșorat): meniul se mută în panoul lateral
  protected readonly peTelefon = toSignal(
    this.breakpoints.observe('(max-width: 719.98px)').pipe(map(r => r.matches)),
    { initialValue: false }
  );

  // TODO (Cezar): afișarea linkurilor după rolul utilizatorului logat
  protected readonly linkuri: LinkMeniu[] = [
    { eticheta: 'Acțiuni', ruta: '/', icon: 'search' },
    { eticheta: 'Acțiunile mele', ruta: '/actiunile-mele', icon: 'event' },
    { eticheta: 'Containerul meu', ruta: '/containerul-meu', icon: 'recycling' }
  ];
}
