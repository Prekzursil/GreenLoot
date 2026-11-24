import { Component, computed, signal } from '@angular/core';
import { DecimalPipe, PercentPipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { MatCardModule } from '@angular/material/card';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatButtonModule } from '@angular/material/button';
import { ContainerSgr } from './container-sgr/container-sgr';
import { PROGRES_INITIAL, ProgresVoluntar } from '../../core/models/progres';

// W04 – „Containerul meu”: progresul voluntarului reprezentat ca un container SGR (varianta B)
@Component({
  selector: 'app-containerul-meu',
  imports: [DecimalPipe, PercentPipe, RouterLink, MatCardModule, MatProgressBarModule, MatButtonModule, ContainerSgr],
  templateUrl: './containerul-meu.html',
  styleUrl: './containerul-meu.scss'
})
export class ContainerulMeu {
  // TODO: GET /api/eu/progres, după ce există autentificarea (Cezar); deocamdată starea unui cont nou
  readonly progres = signal<ProgresVoluntar>(PROGRES_INITIAL);

  readonly procent = computed(() => {
    const p = this.progres();
    return Math.round((100 * p.sticleInContainer) / Math.max(1, p.capacitate));
  });

  readonly sticleRamase = computed(() => {
    const p = this.progres();
    return Math.max(0, p.capacitate - p.sticleInContainer);
  });

  // ce se întâmplă când containerul e plin (Figura 4a)
  readonly etape = [
    { cod: 'umplere', text: 'se umple' },
    { cod: 'crapa', text: 'geamul crapă' },
    { cod: 'perdea', text: 'perdeaua' },
    { cod: 'tub', text: 'BOING! tubul se golește' },
    { cod: 'gol', text: 'gol, de la capăt' }
  ];
}
