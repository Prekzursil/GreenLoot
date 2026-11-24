import { Component, computed, input } from '@angular/core';

// Desenul containerului SGR (Figura 4a din raport), în SVG.
// Etapa 1: containerul static; umplerea cu sticle și fizica lor vin în sprinturile următoare.
@Component({
  selector: 'app-container-sgr',
  templateUrl: './container-sgr.svg',
  styleUrl: './container-sgr.scss'
})
export class ContainerSgr {
  readonly nume = input('');
  readonly sticle = input(0);
  readonly capacitate = input(100);

  readonly eticheta = computed(() =>
    this.nume() ? `SGR · containerul ${this.nume()}` : 'SGR · containerul tău'
  );

  // fereastra de sticlă: y între 120 și 520 (400 px înălțime)
  readonly procent = computed(() =>
    Math.max(0, Math.min(1, this.sticle() / Math.max(1, this.capacitate())))
  );
  readonly inaltimeUmplere = computed(() => 400 * this.procent());
  readonly yUmplere = computed(() => 520 - this.inaltimeUmplere());
}
