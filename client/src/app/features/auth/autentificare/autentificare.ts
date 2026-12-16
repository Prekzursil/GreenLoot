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

  readonly returnUrl = input<string>();

  readonly formular = new FormGroup({
    email: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.email] }),
    parola: new FormControl('', { nonNullable: true, validators: [Validators.required] })
  });

  readonly parolaVizibila = signal(false);

  readonly seTrimite = signal(false);
  readonly eroare = signal<string | null>(null);

  // de ce a fost trimis aici (sesiune expirată sau cont schimbat); se arată o singură dată
  readonly anunt = signal<string | null>(null);

  constructor() {
    const anunt = this.auth.anuntReautentificare();
    if (anunt) {
      this.anunt.set(anunt);
      this.auth.anuntReautentificare.set(null);
    }
  }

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
        this.seTrimite.set(false);
        this.eroare.set(mesajEroare(e));
      }
    });
  }
}
