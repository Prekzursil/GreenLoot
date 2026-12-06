import { Component, inject } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatRadioModule } from '@angular/material/radio';
import { MatButtonModule } from '@angular/material/button';
import { MotivAnulare } from '../../../core/models/panou-coordonator';
import { ETICHETE_MOTIV_ANULARE } from './etichete';

export interface DateAnulare {
  titlu: string;
  nrInscrisi: number;
}

@Component({
  selector: 'app-anulare-dialog',
  imports: [ReactiveFormsModule, MatDialogModule, MatRadioModule, MatButtonModule],
  template: `
    <h2 mat-dialog-title>Anulează acțiunea</h2>
    <mat-dialog-content>
      <p class="subiect">{{ date.titlu }}</p>
      @if (date.nrInscrisi > 0) {
        <p>Acțiunea are {{ date.nrInscrisi }} {{ date.nrInscrisi === 1 ? 'voluntar înscris' : 'voluntari înscriși' }}, care o vor vedea ca anulată.</p>
      }
      <p class="intrebare">Motivul anulării</p>
      <mat-radio-group [formControl]="motiv" class="motive">
        @for (m of motive; track m.valoare) {
          <mat-radio-button [value]="m.valoare">{{ m.eticheta }}</mat-radio-button>
        }
      </mat-radio-group>
      @if (motiv.touched && motiv.invalid) {
        <p class="eroare">Alege motivul anulării.</p>
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" mat-dialog-close>Renunță</button>
      <button mat-flat-button type="button" (click)="confirma()">Anulează acțiunea</button>
    </mat-dialog-actions>
  `,
  styles: `
    :host {
      display: block;
      --mat-sys-primary: var(--gl-culoare-principala);
      --mat-sys-on-primary: #fff;
    }

    .subiect {
      margin: 0 0 12px;
      font-weight: 500;
    }

    .intrebare {
      margin: 16px 0 4px;
    }

    .motive {
      display: flex;
      flex-direction: column;
    }

    .eroare {
      margin: 4px 0 0;
      font-size: 0.75rem;
      color: #b3261e;
    }
  `
})
export class AnulareDialog {
  protected readonly date = inject<DateAnulare>(MAT_DIALOG_DATA);
  private readonly ref = inject<MatDialogRef<AnulareDialog, MotivAnulare>>(MatDialogRef);

  protected readonly motive = (Object.keys(ETICHETE_MOTIV_ANULARE) as MotivAnulare[])
    .map(valoare => ({ valoare, eticheta: ETICHETE_MOTIV_ANULARE[valoare] }));

  protected readonly motiv = new FormControl<MotivAnulare | null>(null, { validators: [Validators.required] });

  protected confirma(): void {
    if (this.motiv.invalid || !this.motiv.value) {
      this.motiv.markAsTouched();
      return;
    }
    this.ref.close(this.motiv.value);
  }
}
