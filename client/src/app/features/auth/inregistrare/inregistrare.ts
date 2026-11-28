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

// regulile parolei, aceleași ca pe server (ASP.NET Core Identity): minim 8 caractere,
// literă mică (a-z), literă mare (A-Z), cifră (0-9) și un caracter special.
// Identity consideră special orice caracter care nu e literă ASCII sau cifră,
// deci și literele cu diacritice (ă, â, î, ș, ț)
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

// W01 – înregistrare: cont nou de voluntar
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

  // pagina de unde a venit utilizatorul (ex. ?returnUrl=/a/slug), păstrată și la trecerea între file
  readonly returnUrl = input<string>();

  // orașele, grupate pe regiuni (GET /api/regiuni)
  readonly regiuni = toSignal(inject(RegiuniService).toate(), { initialValue: [] });

  // lungimile maxime sunt cele din tabela utilizator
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

  // starea fiecărei reguli, actualizată pe măsură ce utilizatorul scrie parola
  private readonly parola = toSignal(this.formular.controls.parola.valueChanges, { initialValue: '' });
  readonly reguli = computed(() => {
    const parola = this.parola();
    return REGULI_PAROLA.map(r => ({ text: r.text, ok: r.test(parola) }));
  });

  // butonul cu ochi din câmpul de parolă: parola se vede în clar sau ca puncte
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
      // după înregistrare utilizatorul este logat direct
      next: () => this.router.navigateByUrl(this.auth.destinatieDupaLogin(this.returnUrl())),
      error: e => {
        this.seTrimite.set(false);
        this.afiseazaErorile(e);
      }
    });
  }

  // erorile serverului (400 date invalide, 409 e-mail folosit) apar sub câmpul la care se referă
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

    // mesajul general apare doar când eroarea nu ține de un câmp anume (ex. server indisponibil)
    this.eroare.set(afisatePeCampuri ? null : mesajEroare(e));
  }
}
