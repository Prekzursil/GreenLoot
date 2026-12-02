import { Component } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { MatCardModule } from '@angular/material/card';
import { MatTabsModule } from '@angular/material/tabs';
import { MatButtonModule } from '@angular/material/button';
import { MatDividerModule } from '@angular/material/divider';

@Component({
  selector: 'app-card-auth',
  imports: [RouterLink, RouterLinkActive, MatCardModule, MatTabsModule, MatButtonModule, MatDividerModule],
  template: `
    <mat-card appearance="outlined" class="card">
      <nav mat-tab-nav-bar [tabPanel]="panou">
        <a mat-tab-link
           routerLink="/autentificare"
           queryParamsHandling="preserve"
           routerLinkActive
           #filaLogin="routerLinkActive"
           [active]="filaLogin.isActive">
          Autentificare
        </a>
        <a mat-tab-link
           routerLink="/inregistrare"
           queryParamsHandling="preserve"
           routerLinkActive
           #filaCont="routerLinkActive"
           [active]="filaCont.isActive">
          Cont nou
        </a>
      </nav>
      <mat-tab-nav-panel #panou>
        <mat-card-content class="continut">
          <ng-content />

          <mat-divider class="separator" />

          <p class="info">Organizezi acțiuni de ecologizare? Cere un cont de coordonator.</p>
          <a mat-stroked-button routerLink="/cerere-coordonator" class="lat">Solicită cont de coordonator</a>
        </mat-card-content>
      </mat-tab-nav-panel>
    </mat-card>
  `,
  styles: `
    /* butoanele, filele și câmpurile din card folosesc culoarea principală din styles.scss */
    :host {
      display: block;
      --mat-sys-primary: var(--gl-culoare-principala);
      --mat-sys-on-primary: #fff;
    }

    .card {
      max-width: 440px;
      margin: 24px auto;
    }

    .continut {
      padding-top: 24px;
    }

    .separator {
      margin: 24px 0 16px;
    }

    .info {
      margin: 0 0 12px;
      color: #555;
      font-size: 0.875rem;
    }

    .lat {
      width: 100%;
    }
  `
})
export class CardAuth {}
