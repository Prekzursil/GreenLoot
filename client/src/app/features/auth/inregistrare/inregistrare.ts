import { Component } from '@angular/core';
import { CardAuth } from '../card-auth/card-auth';

// W01 – înregistrare (Cezar)
@Component({
  selector: 'app-inregistrare',
  imports: [CardAuth],
  template: `
    <app-card-auth>
      <p class="placeholder">În lucru: formularul de înregistrare.</p>
    </app-card-auth>
  `,
  styles: `.placeholder { color: #666; }`
})
export class Inregistrare {}
