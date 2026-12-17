import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { Observable, catchError, of } from 'rxjs';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { RegiuniService } from '../../../core/api/regiuni.service';
import { InstitutiiService } from '../../../core/api/institutii.service';
import { CereriCoordonatorService } from '../../../core/api/cereri-coordonator.service';
import { eroriPeCampuri, mesajEroare } from '../../../core/util/erori-api';
import { LUNGIME_MAXIMA_PAROLA, REGULI_PAROLA, parolaValida } from '../../../core/util/reguli-parola';

@Component({
  selector: 'app-cerere-coordonator',
  imports: [
    RouterLink, ReactiveFormsModule,
    MatCardModule, MatFormFieldModule, MatInputModule, MatSelectModule, MatCheckboxModule,
    MatButtonModule, MatIconModule, MatProgressBarModule
  ],
  templateUrl: './cerere-coordonator.html',
  styleUrl: './cerere-coordonator.scss'
})
export class CerereCoordonator {
  private readonly cereri = inject(CereriCoordonatorService);

  readonly listeIndisponibile = signal(false);

  readonly regiuni = toSignal(this.faraErori(inject(RegiuniService).toate()), { initialValue: [] });
  readonly institutii = toSignal(this.faraErori(inject(InstitutiiService).toate()), { initialValue: [] });

  readonly formular = new FormGroup({
    nume: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(60)] }),
    prenume: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(60)] }),
    email: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.email, Validators.maxLength(256)]
    }),
    parola: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.maxLength(LUNGIME_MAXIMA_PAROLA), parolaValida]
    }),
    orasId: new FormControl<number | null>(null, { validators: [Validators.required] }),
    institutieId: new FormControl<number | null>(null, { validators: [Validators.required] }),
    consimtamantGdpr: new FormControl(false, { nonNullable: true, validators: [Validators.requiredTrue] })
  });

  private readonly parola = toSignal(this.formular.controls.parola.valueChanges, { initialValue: '' });
  readonly reguli = computed(() => {
    const parola = this.parola();
    return REGULI_PAROLA.map(r => ({ text: r.text, ok: r.test(parola) }));
  });

  readonly parolaVizibila = signal(false);
  readonly lungimeParola = LUNGIME_MAXIMA_PAROLA;

  readonly seTrimite = signal(false);
  readonly eroare = signal<string | null>(null);
  readonly confirmare = signal<string | null>(null);

  trimite(): void {
    if (this.formular.invalid) {
      this.formular.markAllAsTouched();
      return;
    }

    this.seTrimite.set(true);
    this.eroare.set(null);

    const date = this.formular.getRawValue();
    this.cereri.trimite({ ...date, orasId: date.orasId!, institutieId: date.institutieId! }).subscribe({
      next: r => {
        this.seTrimite.set(false);
        this.confirmare.set(r.mesaj);
      },
      error: e => {
        this.seTrimite.set(false);
        this.afiseazaErorile(e);
      }
    });
  }

  // o listă care nu se încarcă nu trebuie să blocheze formularul
  private faraErori<T>(sursa: Observable<T[]>): Observable<T[]> {
    return sursa.pipe(
      catchError(() => {
        this.listeIndisponibile.set(true);
        return of([] as T[]);
      })
    );
  }

  private afiseazaErorile(e: unknown): void {
    const peCampuri = eroriPeCampuri(e);
    let afisatePeCampuri = false;

    for (const [camp, mesaje] of Object.entries(peCampuri)) {
      const control = this.formular.get(camp);
      if (control && mesaje.length > 0) {
        control.setErrors({ server: mesaje.join(' ') });
        control.markAsTouched();
        afisatePeCampuri = true;
      }
    }

    this.eroare.set(afisatePeCampuri ? null : mesajEroare(e));
  }
}
