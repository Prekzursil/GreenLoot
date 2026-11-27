import { Component, inject, input, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { AuthService } from '../../../core/auth/auth.service';
import { mesajEroare } from '../../../core/util/erori-api';
import { CardAuth } from '../card-auth/card-auth';

// W01 – login (Cezar)
@Component({
  selector: 'app-autentificare',
  imports: [
    ReactiveFormsModule,
    MatFormFieldModule, MatInputModule, MatButtonModule, MatIconModule, MatProgressBarModule,
    CardAuth
  ],
  templateUrl: './autentificare.html',
  styleUrl: './autentificare.scss'
})
export class Autentificare {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  // pagina de unde a venit utilizatorul (ex. ?returnUrl=/a/slug de la 'Mă înscriu' sau de la o gardă)
  readonly returnUrl = input<string>();

  readonly formular = new FormGroup({
    email: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.email] }),
    parola: new FormControl('', { nonNullable: true, validators: [Validators.required] })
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

    this.auth.autentificare(this.formular.getRawValue()).subscribe({
      next: () => this.router.navigateByUrl(this.auth.destinatieDupaLogin(this.returnUrl())),
      error: e => {
        // 401 (date greșite), 403 (cont suspendat) sau server indisponibil
        this.seTrimite.set(false);
        this.eroare.set(mesajEroare(e));
      }
    });
  }
}
