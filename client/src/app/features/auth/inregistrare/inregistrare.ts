import { Component, computed, inject, input, signal } from '@angular/core';
import { Router } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  FormControl,
  FormGroup,
  ReactiveFormsModule,
  ValidationErrors,
  Validators
} from '@angular/forms';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { AuthService } from '../../../core/auth/auth.service';
import { RegiuniService } from '../../../core/api/regiuni.service';
import { eroriPeCampuri, mesajEroare } from '../../../core/util/erori-api';
import { CardAuth } from '../card-auth/card-auth';

const REGULI_PAROLA = [
  { text: 'cel puțin 8 caractere', test: (p: string) => p.length >= 8 },
  { text: 'o literă mică', test: (p: string) => /[a-z]/.test(p) },
  { text: 'o literă mare', test: (p: string) => /[A-Z]/.test(p) },
  { text: 'o cifră', test: (p: string) => /[0-9]/.test(p) },
  { text: 'un caracter special (ex. !, ?, #)', test: (p: string) => /[^A-Za-z0-9]/.test(p) }
];

function parolaValida(control: AbstractControl): ValidationErrors | null {
  const parola = (control.value as string) ?? '';
  return REGULI_PAROLA.every(r => r.test(parola)) ? null : { reguliParola: true };
}

@Component({
  selector: 'app-inregistrare',
  imports: [
    ReactiveFormsModule,
    MatFormFieldModule, MatInputModule, MatSelectModule, MatCheckboxModule,
    MatButtonModule, MatIconModule, MatProgressBarModule,
    CardAuth
  ],
  templateUrl: './inregistrare.html',
  styleUrl: './inregistrare.scss'
})
export class Inregistrare {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  readonly returnUrl = input<string>();

  readonly regiuni = toSignal(inject(RegiuniService).toate(), { initialValue: [] });

  readonly formular = new FormGroup({
    nume: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(60)] }),
    prenume: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(60)] }),
    email: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.email, Validators.maxLength(256)]
    }),
    parola: new FormControl('', { nonNullable: true, validators: [Validators.required, parolaValida] }),
    orasId: new FormControl<number | null>(null, { validators: [Validators.required] }),
    consimtamantGdpr: new FormControl(false, { nonNullable: true, validators: [Validators.requiredTrue] })
  });

  private readonly parola = toSignal(this.formular.controls.parola.valueChanges, { initialValue: '' });
  readonly reguli = computed(() => {
    const parola = this.parola();
    return REGULI_PAROLA.map(r => ({ text: r.text, ok: r.test(parola) }));
  });

  readonly parolaVizibila = signal(false);

  readonly seTrimite = signal(false);
  readonly eroare = signal<string | null>(null);

  trimite(): void {
    if (this.formular.invalid) {
      this.formular.markAllAsTouched();
      return;
    }

    this.seTrimite.set(true);
    this.eroare.set(null);

    const date = this.formular.getRawValue();
    this.auth.inregistrare({ ...date, orasId: date.orasId! }).subscribe({
      next: () => this.router.navigateByUrl(this.auth.destinatieDupaLogin(this.returnUrl())),
      error: e => {
        this.seTrimite.set(false);
        this.afiseazaErorile(e);
      }
    });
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
