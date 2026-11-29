import { Component, computed, input } from '@angular/core';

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

  readonly procent = computed(() =>
    Math.max(0, Math.min(1, this.sticle() / Math.max(1, this.capacitate())))
  );
  readonly inaltimeUmplere = computed(() => 400 * this.procent());
  readonly yUmplere = computed(() => 520 - this.inaltimeUmplere());
}
