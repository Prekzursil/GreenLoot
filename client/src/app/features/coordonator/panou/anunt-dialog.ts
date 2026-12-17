import { Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatButtonModule } from '@angular/material/button';
import { finalize } from 'rxjs';
import { PanouCoordonatorService } from '../../../core/api/panou-coordonator.service';
import { mesajEroare } from '../../../core/util/erori-api';
import { LUNGIME_MAXIMA_ANUNT, VALIDARI_ANUNT, textInscrisi } from './anunt-logica';

export interface DateAnunt {
  actiuneId: string;
  titlu: string;
  nrInscrisi: number;
}

// Anunțul coordonatorului către voluntarii înscriși la acțiunea lui (CF-C08).
// Trimite anunțul aici, ca eroarea serverului să apară sub câmp; la reușită închide dialogul
// și întoarce câți voluntari au primit notificarea.
@Component({
  selector: 'app-anunt-dialog',
  imports: [ReactiveFormsModule, MatDialogModule, MatFormFieldModule, MatInputModule, MatButtonModule],
  template: `
    <h2 mat-dialog-title>Anunță voluntarii</h2>
    <mat-dialog-content>
      <p class="subiect">{{ date.titlu }}</p>
      <p>
        Anunțul apare ca notificare în aplicație, cu link către acțiune.
        {{ textInscrisi }}.
      </p>
      <mat-form-field appearance="outline" class="lat">
        <mat-label>Mesajul anunțului</mat-label>
        <textarea
          matInput
          [formControl]="mesaj"
          rows="5"
          [maxlength]="lungimeMaxima"
          cdkFocusInitial
        ></textarea>
        <mat-hint align="end">{{ mesaj.value.length }} / {{ lungimeMaxima }}</mat-hint>
        @if (mesaj.hasError('required')) {
          <mat-error>Scrie mesajul anunțului.</mat-error>
        } @else if (mesaj.hasError('maxlength')) {
          <mat-error>Anunțul poate avea cel mult {{ lungimeMaxima }} de caractere.</mat-error>
        } @else if (mesaj.hasError('server')) {
          <mat-error>{{ mesaj.getError('server') }}</mat-error>
        }
      </mat-form-field>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" mat-dialog-close [disabled]="seTrimite()">Renunță</button>
      <button mat-flat-button type="button" (click)="trimite()" [disabled]="seTrimite()">
        Trimite anunțul
      </button>
    </mat-dialog-actions>
  `,
  styles: `
    :host {
      display: block;
      --mat-sys-primary: var(--gl-culoare-principala);
      --mat-sys-on-primary: #fff;
    }

    .subiect {
      margin: 0 0 8px;
      font-weight: 500;
    }

    .lat {
      width: 100%;
    }

    textarea {
      resize: vertical;
    }
  `
})
export class AnuntDialog {
  protected readonly date = inject<DateAnunt>(MAT_DIALOG_DATA);
  private readonly ref = inject<MatDialogRef<AnuntDialog, number>>(MatDialogRef);
  private readonly panou = inject(PanouCoordonatorService);

  protected readonly lungimeMaxima = LUNGIME_MAXIMA_ANUNT;
  protected readonly textInscrisi = textInscrisi(this.date.nrInscrisi);
  protected readonly mesaj = new FormControl('', { nonNullable: true, validators: VALIDARI_ANUNT });
  protected readonly seTrimite = signal(false);

  protected trimite(): void {
    if (this.mesaj.invalid) {
      this.mesaj.markAsTouched();
      return;
    }

    this.seTrimite.set(true);
    this.panou
      .anunta(this.date.actiuneId, this.mesaj.value.trim())
      .pipe(finalize(() => this.seTrimite.set(false)))
      .subscribe({
        next: r => this.ref.close(r.notificari),
        // mesajul serverului (ex. acțiunea nu mai e aprobată), sub câmp
        error: e => {
          this.mesaj.setErrors({ server: mesajEroare(e) });
          this.mesaj.markAsTouched();
        }
      });
  }
}
