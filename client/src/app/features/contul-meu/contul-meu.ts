import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import {
  AbstractControl,
  FormControl,
  FormGroup,
  FormGroupDirective,
  ReactiveFormsModule,
  ValidationErrors,
  Validators
} from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { finalize } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { ContService } from '../../core/api/cont.service';
import { RegiuniService } from '../../core/api/regiuni.service';
import { Rol } from '../../core/models/auth';
import { DateContulMeu } from '../../core/models/cont';
import { eroriPeCampuri, mesajEroare } from '../../core/util/erori-api';
import { LUNGIME_MAXIMA_PAROLA, REGULI_PAROLA, parolaValida } from '../../core/util/reguli-parola';

const ETICHETE_ROL: Record<Rol, string> = {
  VOLUNTAR: 'Voluntar',
  COORDONATOR: 'Coordonator',
  ADMIN: 'Administrator'
};

function coincideCuParolaNoua(control: AbstractControl): ValidationErrors | null {
  const noua = control.parent?.get('parolaNoua')?.value;
  return control.value && control.value !== noua ? { diferite: true } : null;
}

@Component({
  selector: 'app-contul-meu',
  imports: [
    DatePipe,
    ReactiveFormsModule,
    MatButtonModule,
    MatCardModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressBarModule,
    MatSelectModule
  ],
  templateUrl: './contul-meu.html',
  styleUrl: './contul-meu.scss'
})
export class ContulMeu implements OnInit {
  private readonly cont = inject(ContService);
  private readonly auth = inject(AuthService);
  private readonly snackBar = inject(MatSnackBar);

  protected readonly regiuni = toSignal(inject(RegiuniService).toate(), { initialValue: [] });

  protected readonly date = signal<DateContulMeu | null>(null);
  protected readonly eroareIncarcare = signal<string | null>(null);

  protected readonly formularDate = new FormGroup({
    nume: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(60)] }),
    prenume: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(60)] }),
    orasId: new FormControl<number | null>(null, { validators: [Validators.required] })
  });
  protected readonly seSalveaza = signal(false);
  protected readonly eroareDate = signal<string | null>(null);
  protected readonly conflictDate = signal(false);

  private readonly valoriDate = toSignal(this.formularDate.valueChanges, { initialValue: this.formularDate.value });
  protected readonly areModificari = computed(() => {
    const d = this.date();
    this.valoriDate();
    if (!d) return false;
    const v = this.formularDate.getRawValue();
    return v.nume.trim() !== d.nume || v.prenume.trim() !== d.prenume || v.orasId !== d.orasId;
  });

  protected readonly orasBlocat = computed(() => {
    const din = this.date()?.orasModificabilDin;
    return !!din && new Date(din).getTime() > Date.now();
  });

  protected readonly formularParola = new FormGroup({
    parolaCurenta: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.maxLength(LUNGIME_MAXIMA_PAROLA)]
    }),
    parolaNoua: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.maxLength(LUNGIME_MAXIMA_PAROLA), parolaValida]
    }),
    confirmare: new FormControl('', { nonNullable: true, validators: [Validators.required, coincideCuParolaNoua] })
  });
  protected readonly lungimeParola = LUNGIME_MAXIMA_PAROLA;
  protected readonly seSchimbaParola = signal(false);
  protected readonly eroareParola = signal<string | null>(null);
  protected readonly parolaCurentaVizibila = signal(false);
  protected readonly parolaNouaVizibila = signal(false);

  private readonly parolaNoua = toSignal(this.formularParola.controls.parolaNoua.valueChanges, { initialValue: '' });
  protected readonly reguli = computed(() => {
    const parola = this.parolaNoua();
    return REGULI_PAROLA.map(r => ({ text: r.text, ok: r.test(parola) }));
  });

  constructor() {
    this.formularParola.controls.parolaNoua.valueChanges
      .pipe(takeUntilDestroyed())
      .subscribe(() => this.formularParola.controls.confirmare.updateValueAndValidity({ emitEvent: false }));
  }

  ngOnInit(): void {
    this.incarca();
  }

  protected incarca(): void {
    this.eroareIncarcare.set(null);
    this.eroareDate.set(null);
    this.conflictDate.set(false);
    this.date.set(null);
    this.cont.date().subscribe({
      next: d => this.aplica(d),
      error: (e: HttpErrorResponse) => this.eroareIncarcare.set(mesajEroare(e))
    });
  }

  protected eticheta(rol: Rol): string {
    return ETICHETE_ROL[rol] ?? rol;
  }

  protected salveazaDatele(): void {
    if (this.formularDate.invalid) {
      this.formularDate.markAllAsTouched();
      return;
    }
    if (!this.areModificari()) return;

    const v = this.formularDate.getRawValue();
    this.seSalveaza.set(true);
    this.eroareDate.set(null);
    this.conflictDate.set(false);
    this.cont
      .modifica({ nume: v.nume.trim(), prenume: v.prenume.trim(), orasId: v.orasId! })
      .pipe(finalize(() => this.seSalveaza.set(false)))
      .subscribe({
        next: d => {
          this.aplica(d);
          this.auth.actualizeazaNumele(d.nume, d.prenume);
          this.snackBar.open('Datele contului au fost salvate.', 'OK', { duration: 4000 });
        },
        error: e => {
          this.conflictDate.set(e instanceof HttpErrorResponse && e.status === 409);
          this.eroareDate.set(this.peCampuri(this.formularDate, e));
        }
      });
  }

  protected schimbaParola(directiva: FormGroupDirective): void {
    if (this.formularParola.invalid) {
      this.formularParola.markAllAsTouched();
      return;
    }

    const v = this.formularParola.getRawValue();
    this.seSchimbaParola.set(true);
    this.eroareParola.set(null);
    this.cont
      .schimbaParola({ parolaCurenta: v.parolaCurenta, parolaNoua: v.parolaNoua })
      .pipe(finalize(() => this.seSchimbaParola.set(false)))
      .subscribe({
        next: () => {
          directiva.resetForm();
          this.parolaCurentaVizibila.set(false);
          this.parolaNouaVizibila.set(false);
          this.snackBar.open('Parola a fost schimbată.', 'OK', { duration: 4000 });
        },
        error: e => this.eroareParola.set(this.peCampuri(this.formularParola, e))
      });
  }

  private aplica(d: DateContulMeu): void {
    this.date.set(d);
    this.formularDate.reset({ nume: d.nume, prenume: d.prenume, orasId: d.orasId });
    if (this.orasBlocat()) {
      this.formularDate.controls.orasId.disable();
    } else {
      this.formularDate.controls.orasId.enable();
    }
  }

  // erorile pe câmpuri apar sub câmpuri; restul, ca mesaj sub formular
  private peCampuri(formular: FormGroup, e: unknown): string | null {
    let peCampuri = false;
    for (const [camp, mesaje] of Object.entries(eroriPeCampuri(e))) {
      const control = formular.get(camp);
      if (control && control.enabled && mesaje.length > 0) {
        control.setErrors({ server: mesaje.join(' ') });
        control.markAsTouched();
        peCampuri = true;
      }
    }
    return peCampuri ? null : mesajEroare(e);
  }
}
