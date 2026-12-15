import { DatePipe } from '@angular/common';
import { Component, DestroyRef, OnInit, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatBadgeModule } from '@angular/material/badge';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { NavigationEnd, Router } from '@angular/router';
import { filter } from 'rxjs';
import { NotificariService } from '../../../core/api/notificari.service';
import { Notificare } from '../../../core/models/notificare';

// Clopoțelul din meniu (CF-V10, CF-C08): numărul de necitite, lista și marcarea ca citite
@Component({
  selector: 'app-clopotel',
  imports: [DatePipe, MatBadgeModule, MatButtonModule, MatIconModule, MatMenuModule],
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

      @for (n of serviciu.elemente(); track n.id) {
        <button mat-menu-item class="notificare" [class.necitita]="!n.citita" (click)="deschide(n)">
          <span class="mesaj">{{ n.mesaj }}</span>
          <span class="data">{{ n.creataLa | date: 'd MMM, HH:mm' }}</span>
        </button>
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
    .notificare { height: auto !important; min-height: 56px; line-height: 1.3; white-space: normal; padding: 8px 16px; }
    .notificare .mesaj { display: block; max-width: 340px; }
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

  protected deschide(n: Notificare): void {
    this.serviciu.marcheazaCitita(n).subscribe({ error: () => {} });
    if (n.link) this.router.navigateByUrl(n.link);
  }

  protected toateCitite(): void {
    this.serviciu.marcheazaToateCitite().subscribe({ error: () => {} });
  }
}
