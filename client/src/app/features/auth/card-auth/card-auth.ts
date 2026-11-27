import { Component } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { MatCardModule } from '@angular/material/card';
import { MatTabsModule } from '@angular/material/tabs';

// W01 – cardul comun al ecranelor de autentificare și înregistrare, cu cele două file din wireframe
// queryParamsHandling="preserve" păstrează returnUrl la trecerea de la o filă la alta
@Component({
  selector: 'app-card-auth',
  imports: [RouterLink, RouterLinkActive, MatCardModule, MatTabsModule],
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
        </mat-card-content>
      </mat-tab-nav-panel>
    </mat-card>
  `,
  styles: `
    .card {
      max-width: 440px;
      margin: 24px auto;
    }

    .continut {
      padding-top: 24px;
    }
  `
})
export class CardAuth {}
