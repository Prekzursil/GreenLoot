import { Component, computed, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { BreakpointObserver } from '@angular/cdk/layout';
import { toSignal } from '@angular/core/rxjs-interop';
import { map } from 'rxjs';
import { MatToolbarModule } from '@angular/material/toolbar';
import { MatSidenavModule } from '@angular/material/sidenav';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { IstoricNavigare } from './core/util/istoric-navigare';
import { AuthService } from './core/auth/auth.service';
// componentul meniului se încarcă după primul desen (vezi app.html); tipul se importă aparte, ca
// importul componentului să rămână doar cel amânat și lista Material să iasă din pachetul inițial
import { MeniuLateral } from './features/meniu-lateral/meniu-lateral';
import type { LinkMeniu } from './features/meniu-lateral/meniu-lateral';
import { Clopotel } from './features/notificari/clopotel/clopotel';

@Component({
  selector: 'app-root',
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    MatToolbarModule,
    MatSidenavModule,
    MatIconModule,
    MatButtonModule,
    MeniuLateral,
    Clopotel
  ],
  templateUrl: './app.html',
  styleUrl: './app.scss'
})
export class App {
  private readonly breakpoints = inject(BreakpointObserver);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  private readonly istoric = inject(IstoricNavigare);

  protected readonly peTelefon = toSignal(
    this.breakpoints.observe('(max-width: 719.98px)').pipe(map(r => r.matches)),
    { initialValue: false }
  );

  protected readonly utilizator = this.auth.utilizator;

  private readonly toateLinkurile: LinkMeniu[] = [
    { eticheta: 'Acțiuni', ruta: '/', icon: 'search' },
    { eticheta: 'Acțiunile mele', ruta: '/actiunile-mele', icon: 'event', roluri: ['VOLUNTAR'] },
    { eticheta: 'Containerul meu', ruta: '/containerul-meu', icon: 'recycling', roluri: ['VOLUNTAR'] },
    { eticheta: 'Harta', ruta: '/harta', icon: 'map', roluri: ['VOLUNTAR'] },
    { eticheta: 'Clasamente', ruta: '/clasamente', icon: 'leaderboard', roluri: ['VOLUNTAR'] },
    { eticheta: 'Panoul meu', ruta: '/coordonator', icon: 'dashboard', roluri: ['COORDONATOR'] },
    { eticheta: 'Moderare', ruta: '/admin/moderare', icon: 'fact_check', roluri: ['ADMIN'] }
  ];

  protected readonly linkuri = computed(() => {
    const rol = this.auth.rol();
    return this.toateLinkurile.filter(l => !l.roluri || (rol !== null && l.roluri.includes(rol)));
  });

  // starea sesiunii (token, utilizator, notificări) o șterge AuthService.iesire()
  protected iesire(): void {
    this.auth.iesire();
    this.router.navigateByUrl('/');
  }
}
