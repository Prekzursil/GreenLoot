import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { Component, DestroyRef, OnInit, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatBadgeModule } from '@angular/material/badge';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { NavigationEnd, Router, RouterLink } from '@angular/router';
import { filter } from 'rxjs';
import { NotificariService } from '../../../core/api/notificari.service';
import { Notificare } from '../../../core/models/notificare';
import { etichetaNotificare, iconitaNotificare, linkNotificare } from '../notificari-tipuri';

// Clopoțelul din meniu (CF-V10, CF-C08): numărul de necitite, lista și marcarea ca citite
@Component({
  selector: 'app-clopotel',
  imports: [DatePipe, NgTemplateOutlet, RouterLink, MatBadgeModule, MatButtonModule, MatIconModule, MatMenuModule],
  template: `
    <button
      mat-icon-button
      [matMenuTriggerFor]="meniu"
      (menuOpened)="reincarca()"
      [attr.aria-label]="'Notificări, ' + serviciu.necitite() + ' necitite'"
    >
      <mat-icon
        [matBadge]="serviciu.necitite()"
        [matBadgeHidden]="serviciu.necitite() === 0"
        matBadgeColor="warn"
        matBadgeSize="small"
        aria-hidden="false"
      >notifications</mat-icon>
    </button>

    <mat-menu #meniu="matMenu" xPosition="before" class="meniu-notificari">
      <div class="antet" (click)="$event.stopPropagation()">
        <strong>Notificări</strong>
        @if (serviciu.necitite() > 0) {
          <button mat-button type="button" (click)="toateCitite()">Marchează toate ca citite</button>
        }
      </div>

      <!-- conținutul unei notificări: iconița și eticheta tipului, mesajul de la server și data -->
      <ng-template #continut let-n>
        <mat-icon class="tip" aria-hidden="true">{{ iconita(n.tip) }}</mat-icon>
        <span class="text">
          <span class="tip-text">{{ eticheta(n.tip) }}</span>
          <span class="mesaj">{{ n.mesaj }}</span>
          <span class="data">{{ n.creataLa | date: 'd MMM, HH:mm' }}</span>
        </span>
      </ng-template>

      <!-- cu link: element de meniu-ancoră, ca să meargă la pagina notificării prin routerLink -->
      @for (n of serviciu.elemente(); track n.id) {
        @if (link(n.link); as ruta) {
          <a mat-menu-item class="notificare" [class.necitita]="!n.citita" [routerLink]="ruta" (click)="marcat(n)">
            <ng-container *ngTemplateOutlet="continut; context: { $implicit: n }" />
          </a>
        } @else {
          <button mat-menu-item class="notificare" [class.necitita]="!n.citita" (click)="marcat(n)">
            <ng-container *ngTemplateOutlet="continut; context: { $implicit: n }" />
          </button>
        }
      } @empty {
        <p class="gol">Nu ai notificări.</p>
      }
    </mat-menu>
  `,
  styles: `
    :host { display: inline-flex; }
    .antet {
      display: flex; align-items: center; justify-content: space-between;
      gap: 8px; padding: 4px 8px 4px 16px; min-width: 300px;
    }
    .notificare {
      height: auto !important;
      min-height: 56px;
      line-height: 1.3;
      white-space: normal;
      padding: 8px 16px;
      text-decoration: none;
      color: inherit;
      align-items: flex-start;
    }
    .notificare .tip {
      margin-right: 12px;
      margin-top: 2px;
      flex-shrink: 0;
      color: var(--gl-culoare-principala);
    }
    .notificare .text { display: block; flex: 1 1 auto; min-width: 0; }
    .notificare .tip-text {
      display: block;
      font-size: 0.7rem;
      letter-spacing: 0.4px;
      text-transform: uppercase;
      color: #777;
    }
    .notificare .mesaj { display: block; max-width: 100%; overflow-wrap: anywhere; }
    .notificare .data { display: block; font-size: 0.75rem; color: #777; margin-top: 2px; }
    .necitita { background: #eef6ee; }
    .necitita .mesaj { font-weight: 600; }
    .gol { padding: 8px 16px; margin: 0; color: #666; }
  `
})
export class Clopotel implements OnInit {
  protected readonly serviciu = inject(NotificariService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly iconita = iconitaNotificare;
  protected readonly eticheta = etichetaNotificare;
  // null dacă notificarea nu are o rută a aplicației
  protected readonly link = linkNotificare;

  ngOnInit(): void {
    this.reincarca();
    // la fiecare navigare se actualizează numărul de necitite
    this.router.events
      .pipe(
        filter(e => e instanceof NavigationEnd),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(() => this.reincarca());
  }

  protected reincarca(): void {
    this.serviciu.incarca().subscribe({ error: () => {} });
  }

  // la deschiderea unei notificări se marchează ca citită; navigarea o face routerLink din șablon,
  // iar pentru notificările fără rută elementul rămâne un buton simplu
  protected marcat(n: Notificare): void {
    this.serviciu.marcheazaCitita(n).subscribe({ error: () => {} });
  }

  protected toateCitite(): void {
    this.serviciu.marcheazaToateCitite().subscribe({ error: () => {} });
  }
}
