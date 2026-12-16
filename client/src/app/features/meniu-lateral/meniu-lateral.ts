import { Component, input, output } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { MatListModule } from '@angular/material/list';
import { Rol, UtilizatorAutentificat } from '../../core/models/auth';

export interface LinkMeniu {
  eticheta: string;
  ruta: string;
  icon: string;
  roluri?: Rol[];
}

// Meniul din sertarul de pe telefon (se deschide cu butonul „Deschide meniul” din bară).
// E un component aparte, încărcat după primul desen (vezi app.html): lista Material de aici
// aduce după ea tot @angular/forms, de care celelalte pagini nu au nevoie la deschidere.
@Component({
  selector: 'app-meniu-lateral',
  imports: [RouterLink, RouterLinkActive, MatIconModule, MatListModule],
  template: `
    <mat-nav-list>
      @for (link of linkuri(); track link.ruta) {
        <a
          mat-list-item
          [routerLink]="link.ruta"
          routerLinkActive="activ"
          [routerLinkActiveOptions]="{ exact: link.ruta === '/' }"
          (click)="inchide.emit()"
        >
          <mat-icon matListItemIcon>{{ link.icon }}</mat-icon>
          <span matListItemTitle>{{ link.eticheta }}</span>
        </a>
      }
      @if (utilizator(); as u) {
        <div mat-subheader>{{ u.prenume }} {{ u.nume }}</div>
        <a mat-list-item routerLink="/cont" routerLinkActive="activ" (click)="inchide.emit()">
          <mat-icon matListItemIcon>manage_accounts</mat-icon>
          <span matListItemTitle>Contul meu</span>
        </a>
        <button mat-list-item type="button" (click)="iesire.emit(); inchide.emit()">
          <mat-icon matListItemIcon>logout</mat-icon>
          <span matListItemTitle>Ieșire</span>
        </button>
      } @else {
        <a mat-list-item routerLink="/autentificare" (click)="inchide.emit()">
          <mat-icon matListItemIcon>login</mat-icon>
          <span matListItemTitle>Autentificare</span>
        </a>
      }
    </mat-nav-list>
  `,
  styles: `
    .activ {
      background: rgba(46, 125, 50, 0.12);
    }
  `
})
export class MeniuLateral {
  readonly linkuri = input.required<LinkMeniu[]>();
  readonly utilizator = input<UtilizatorAutentificat | null>(null);

  // sertarul se închide după orice alegere; `iesire` face același lucru ca butonul „Ieșire” din bară
  readonly inchide = output<void>();
  readonly iesire = output<void>();
}
