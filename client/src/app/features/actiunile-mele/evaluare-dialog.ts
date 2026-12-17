import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { finalize } from 'rxjs';
import { EvaluariService } from '../../core/api/evaluari.service';
import { EvaluareRaspuns } from '../../core/models/evaluare';
import { mesajEroare } from '../../core/util/erori-api';

export interface DateEvaluare {
  actiuneId: string;
  titlu: string;
}

// „reincarca”: evaluarea nu mai e posibilă (de exemplu, trimisă deja din altă filă)
export type RezultatEvaluare = EvaluareRaspuns | 'reincarca';

const ETICHETE_NOTA = ['Slabă', 'Acceptabilă', 'Bună', 'Foarte bună', 'Excelentă'];
// aceeași limită ca pe server (EvaluareRequest.Comentariu, ca și coloana din baza de date)
const LUNGIME_MAXIMA = 1000;

@Component({
  selector: 'app-evaluare-dialog',
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule
  ],
  template: `
    <h2 mat-dialog-title>Evaluează acțiunea</h2>
    <mat-dialog-content>
      <p class="subiect">{{ date.titlu }}</p>

      <p class="intrebare" id="eticheta-nota">Cum ți s-a părut acțiunea?</p>
      <div class="stele" role="radiogroup" aria-labelledby="eticheta-nota" (keydown)="tasta($event)">
        @for (n of note; track n) {
          <button
            mat-icon-button
            type="button"
            role="radio"
            [attr.aria-checked]="nota.value === n"
            [attr.aria-label]="n + ' din 5: ' + eticheta(n)"
            [attr.tabindex]="(nota.value ?? 1) === n ? 0 : -1"
            [class.aleasa]="(nota.value ?? 0) >= n"
            [disabled]="seTrimite() || blocata()"
            (click)="alege(n)"
          >
            <mat-icon>{{ (nota.value ?? 0) >= n ? 'star' : 'star_border' }}</mat-icon>
          </button>
        }
        <span class="eticheta-nota">{{ nota.value ? eticheta(nota.value) : '' }}</span>
      </div>
      @if (nota.touched && nota.invalid) {
        <p class="eroare">Alege o notă de la 1 la 5.</p>
      }

      <mat-form-field appearance="outline" class="comentariu" subscriptSizing="dynamic">
        <mat-label>Comentariu (opțional)</mat-label>
        <textarea matInput [formControl]="comentariu" rows="4" [maxlength]="lungimeMaxima"></textarea>
        <mat-hint align="end">{{ comentariu.value.length }} / {{ lungimeMaxima }}</mat-hint>
      </mat-form-field>

      <p class="nota">Primești 5 XP pentru evaluare. Coordonatorul nu vede cine a dat nota, iar evaluarea nu se mai poate modifica după trimitere.</p>

      @if (eroare()) {
        <p class="eroare" role="alert">{{ eroare() }}</p>
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      @if (blocata()) {
        <button mat-flat-button type="button" (click)="inchide()">Închide</button>
      } @else {
        <button mat-button type="button" mat-dialog-close [disabled]="seTrimite()">Renunță</button>
        <button mat-flat-button type="button" (click)="trimite()" [disabled]="seTrimite()">Trimite evaluarea</button>
      }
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
      margin: 8px 0 0;
    }

    .stele {
      display: flex;
      align-items: center;
      flex-wrap: wrap;
      margin: 4px 0 8px -8px;
    }

    .stele button {
      color: #9e9e9e;
    }

    .stele button.aleasa {
      color: #f9a825;
    }

    .eticheta-nota {
      margin-left: 8px;
      font-weight: 500;
    }

    .comentariu {
      width: 100%;
      margin-top: 8px;
    }

    .nota {
      margin: 12px 0 0;
      font-size: 0.85rem;
      color: #555;
    }

    .eroare {
      margin: 4px 0 0;
      font-size: 0.85rem;
      color: #b3261e;
    }
  `
})
export class EvaluareDialog {
  protected readonly date = inject<DateEvaluare>(MAT_DIALOG_DATA);
  private readonly ref = inject<MatDialogRef<EvaluareDialog, RezultatEvaluare>>(MatDialogRef);
  private readonly evaluari = inject(EvaluariService);

  protected readonly note = [1, 2, 3, 4, 5];
  protected readonly lungimeMaxima = LUNGIME_MAXIMA;

  protected readonly nota = new FormControl<number | null>(null, {
    validators: [Validators.required, Validators.min(1), Validators.max(5)]
  });
  protected readonly comentariu = new FormControl('', {
    nonNullable: true,
    validators: [Validators.maxLength(LUNGIME_MAXIMA)]
  });

  protected readonly seTrimite = signal(false);
  protected readonly eroare = signal<string | null>(null);
  protected readonly blocata = signal(false);

  protected eticheta(n: number): string {
    return ETICHETE_NOTA[n - 1] ?? '';
  }

  protected alege(n: number): void {
    this.nota.setValue(n);
    this.nota.markAsTouched();
  }

  // săgețile schimbă nota, ca la un grup de butoane radio
  protected tasta(e: KeyboardEvent): void {
    const pas = e.key === 'ArrowRight' || e.key === 'ArrowUp' ? 1 : e.key === 'ArrowLeft' || e.key === 'ArrowDown' ? -1 : 0;
    if (!pas || this.seTrimite() || this.blocata()) return;

    e.preventDefault();
    const noua = Math.min(5, Math.max(1, (this.nota.value ?? 0) + pas));
    this.alege(noua);
    const butoane = (e.currentTarget as HTMLElement).querySelectorAll<HTMLButtonElement>('button');
    butoane[noua - 1]?.focus();
  }

  protected trimite(): void {
    if (this.nota.invalid || this.comentariu.invalid || !this.nota.value) {
      this.nota.markAsTouched();
      return;
    }

    const text = this.comentariu.value.trim();
    this.seTrimite.set(true);
    this.eroare.set(null);
    this.evaluari
      .evalueaza(this.date.actiuneId, { nota: this.nota.value, comentariu: text || null })
      .pipe(finalize(() => this.seTrimite.set(false)))
      .subscribe({
        next: r => this.ref.close(r),
        error: (e: HttpErrorResponse) => {
          this.eroare.set(mesajEroare(e));
          if (e.status === 409 || e.status === 404) this.blocata.set(true);
        }
      });
  }

  protected inchide(): void {
    this.ref.close('reincarca');
  }
}
