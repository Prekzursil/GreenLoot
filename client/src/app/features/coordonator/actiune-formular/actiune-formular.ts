import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar, MatSnackBarModule } from '@angular/material/snack-bar';
import { Router, RouterLink } from '@angular/router';
import { ActiuniCoordonatorService } from '../../../core/api/actiuni-coordonator.service';
import { RegiuniService } from '../../../core/api/regiuni.service';
import { ActiuneFormular, ActiuneRequest } from '../../../core/models/actiune-coordonator';
import { eroriPeCampuri, mesajEroare } from '../../../core/util/erori-api';

const ORA_MS = 60 * 60 * 1000;

// "2026-12-20T10:00" (ora locală din câmp) devine data UTC trimisă la server
function dinLocalInIso(valoare: string): string {
  return new Date(valoare).toISOString();
}

// invers: data UTC de la server devine ora locală pentru câmpul datetime-local
function dinIsoInLocal(iso: string): string {
  const d = new Date(iso);
  const doua = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${doua(d.getMonth() + 1)}-${doua(d.getDate())}T${doua(d.getHours())}:${doua(d.getMinutes())}`;
}

@Component({
  selector: 'app-actiune-formular',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    MatButtonModule,
    MatFormFieldModule,
    MatInputModule,
    MatProgressBarModule,
    MatSelectModule,
    MatSnackBarModule
  ],
  templateUrl: './actiune-formular.html',
  styleUrl: './actiune-formular.scss'
})
export class ActiuneFormularPagina implements OnInit {
  private readonly serviciu = inject(ActiuniCoordonatorService);
  private readonly router = inject(Router);
  private readonly snackBar = inject(MatSnackBar);

  // vine din ruta /coordonator/actiune/:id/modifica; lipsește la propunere
  readonly id = input<string>();

  readonly regiuni = toSignal(inject(RegiuniService).toate(), { initialValue: [] });
  readonly materiale = toSignal(this.serviciu.materiale(), { initialValue: [] });

  readonly formular = new FormGroup({
    titlu: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(120)] }),
    orasId: new FormControl<number | null>(null, { validators: [Validators.required] }),
    descriere: new FormControl('', { nonNullable: true }),
    inceput: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    durataOre: new FormControl<number | null>(null, { validators: [Validators.required, Validators.min(0.5)] }),
    nrLocuri: new FormControl<number | null>(null, { validators: [Validators.required, Validators.min(1)] }),
    materialeIds: new FormControl<number[]>([], { nonNullable: true, validators: [Validators.required] }),
    echipament: new FormControl('', { nonNullable: true }),
    tinuta: new FormControl('', { nonNullable: true }),
    instructiuni: new FormControl('', { nonNullable: true }),
    lat: new FormControl<number | null>(null),
    lng: new FormControl<number | null>(null)
  });

  readonly seIncarca = signal(false);
  readonly seTrimite = signal(false);
  readonly eroare = signal<string | null>(null);
  readonly actiune = signal<ActiuneFormular | null>(null);

  readonly esteModificare = computed(() => !!this.id());
  readonly motiv = computed(() => this.actiune()?.motivRespingere ?? null);

  // se poate modifica doar în aceste stări (la fel ca pe server)
  readonly poateFiModificata = computed(() => {
    const status = this.actiune()?.status;
    return !status || ['PROPUSA', 'RESPINSA', 'APROBATA'].includes(status);
  });

  ngOnInit(): void {
    const id = this.id();
    if (!id) return;

    this.seIncarca.set(true);
    this.serviciu.pentruFormular(id).subscribe({
      next: a => {
        this.actiune.set(a);
        this.completeaza(a);
        this.seIncarca.set(false);
      },
      error: e => {
        this.eroare.set(mesajEroare(e));
        this.seIncarca.set(false);
      }
    });
  }

  private completeaza(a: ActiuneFormular): void {
    const durata = (new Date(a.sfarsit).getTime() - new Date(a.inceput).getTime()) / ORA_MS;
    this.formular.patchValue({
      titlu: a.titlu,
      orasId: a.orasId,
      descriere: a.descriere,
      inceput: dinIsoInLocal(a.inceput),
      durataOre: Math.round(durata * 100) / 100,
      nrLocuri: a.nrLocuri,
      materialeIds: a.materialeIds,
      echipament: a.echipament ?? '',
      tinuta: a.tinuta ?? '',
      instructiuni: a.instructiuni ?? '',
      lat: a.lat,
      lng: a.lng
    });
  }

  trimite(): void {
    if (this.formular.invalid) {
      this.formular.markAllAsTouched();
      return;
    }

    const f = this.formular.getRawValue();
    const inceput = new Date(f.inceput);
    const cerere: ActiuneRequest = {
      titlu: f.titlu,
      orasId: f.orasId!,
      descriere: f.descriere || null,
      inceput: inceput.toISOString(),
      sfarsit: new Date(inceput.getTime() + f.durataOre! * ORA_MS).toISOString(),
      nrLocuri: f.nrLocuri!,
      materialeIds: f.materialeIds,
      echipament: f.echipament || null,
      tinuta: f.tinuta || null,
      instructiuni: f.instructiuni || null,
      lat: f.lat,
      lng: f.lng
    };

    this.seTrimite.set(true);
    this.eroare.set(null);

    const id = this.id();
    const apel = id ? this.serviciu.modifica(id, cerere) : this.serviciu.propune(cerere);

    apel.subscribe({
      next: r => {
        const mesaj =
          r.status === 'PROPUSA' ? 'Acțiunea a fost trimisă spre aprobare.' : 'Modificările au fost salvate.';
        this.snackBar.open(mesaj, 'OK', { duration: 5000 });
        this.router.navigateByUrl('/coordonator');
      },
      error: e => {
        this.seTrimite.set(false);
        this.afiseazaErorile(e);
      }
    });
  }

  private afiseazaErorile(e: unknown): void {
    const peCampuri = eroriPeCampuri(e);
    let afisate = false;

    for (const [camp, mesaje] of Object.entries(peCampuri)) {
      // serverul trimite "sfarsit", iar în formular avem durata
      const control = this.formular.get(camp === 'sfarsit' ? 'durataOre' : camp);
      if (control && mesaje.length > 0) {
        control.setErrors({ server: mesaje.join(' ') });
        control.markAsTouched();
        afisate = true;
      }
    }

    this.eroare.set(afisate ? 'Verifică câmpurile marcate.' : mesajEroare(e as HttpErrorResponse));
  }
}