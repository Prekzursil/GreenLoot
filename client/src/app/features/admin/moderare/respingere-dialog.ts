import { Component, inject } from '@angular/core';
import { AbstractControl, FormControl, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatButtonModule } from '@angular/material/button';

export interface DateRespingere {
  titlu: string;
  subiect: string;
}

export const LUNGIME_MAXIMA_MOTIV = 500;

function textObligatoriu(control: AbstractControl): ValidationErrors | null {
  return ((control.value as string) ?? '').trim() ? null : { required: true };
}

@Component({
  selector: 'app-respingere-dialog',
  imports: [ReactiveFormsModule, MatDialogModule, MatFormFieldModule, MatInputModule, MatButtonModule],
  template: `
    <h2 mat-dialog-title>{{ date.titlu }}</h2>
    <mat-dialog-content>
      <p class="subiect">{{ date.subiect }}</p>
      <mat-form-field appearance="outline" class="lat">
        <mat-label>Motivul respingerii</mat-label>
        <textarea matInput [formControl]="motiv" rows="4" [maxlength]="lungimeMaxima" cdkFocusInitial></textarea>
        <mat-hint align="end">{{ motiv.value.length }} / {{ lungimeMaxima }}</mat-hint>
        @if (motiv.hasError('required')) {
          <mat-error>Motivul este obligatoriu.</mat-error>
        }
      </mat-form-field>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" mat-dialog-close>Renunță</button>
      <button mat-flat-button type="button" (click)="confirma()">Respinge</button>
    </mat-dialog-actions>
  `,
  styles: `
    :host {
      display: block;
      --mat-sys-primary: var(--gl-culoare-principala);
      --mat-sys-on-primary: #fff;
    }

    .subiect {
      margin: 0 0 16px;
      font-weight: 500;
    }

    .lat {
      width: 100%;
    }
  `
})
export class RespingereDialog {
  protected readonly date = inject<DateRespingere>(MAT_DIALOG_DATA);
  private readonly ref = inject<MatDialogRef<RespingereDialog, string>>(MatDialogRef);

  protected readonly lungimeMaxima = LUNGIME_MAXIMA_MOTIV;
  protected readonly motiv = new FormControl('', {
    nonNullable: true,
    validators: [textObligatoriu, Validators.maxLength(LUNGIME_MAXIMA_MOTIV)]
  });

  protected confirma(): void {
    if (this.motiv.invalid) {
      this.motiv.markAsTouched();
      return;
    }
    this.ref.close(this.motiv.value.trim());
  }
}
