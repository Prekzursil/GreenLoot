import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { Router, RouterLink } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { MatDatepickerModule } from '@angular/material/datepicker';
import { MatInputModule } from '@angular/material/input';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { ActiuniService } from '../../../core/api/actiuni.service';
import { RegiuniService } from '../../../core/api/regiuni.service';
import { ActiuneSumar, FiltreActiuni, OrdonareActiuni, Pagina } from '../../../core/models/actiune';
import { culoareMaterial, dataIso } from '../../../core/util/materiale';
import { HartaActiuni } from '../harta-actiuni/harta-actiuni';
import { AuthService } from '../../../core/auth/auth.service';
import { InsignaRang } from '../../../shared/insigna-rang/insigna-rang';

@Component({
  selector: 'app-lista-actiuni',
  imports: [
    DatePipe, RouterLink, ReactiveFormsModule,
    MatCardModule, MatFormFieldModule, MatSelectModule, MatDatepickerModule, MatInputModule,
    MatButtonModule, MatIconModule, MatPaginatorModule, MatProgressBarModule,
    MatButtonToggleModule, HartaActiuni, InsignaRang
  ],
  templateUrl: './lista-actiuni.html',
  styleUrl: './lista-actiuni.scss'
})
export class ListaActiuni {
  private readonly actiuniService = inject(ActiuniService);
  private readonly router = inject(Router);

  readonly dimensiunePagina = 6;

  readonly regiune = input<string>();
  readonly oras = input<string>();
  readonly de = input<string>();
  readonly pana = input<string>();
  readonly pagina = input<string>();
  readonly vedere = input<string>();
  readonly ordonare = input<string>();

  // apropierea se calculează față de orașul din cont, deci doar pentru utilizatorii logați
  readonly poateApropiere = inject(AuthService).esteLogat;

  readonly ordonareAleasa = computed<OrdonareActiuni>(() => {
    const o = this.ordonare();
    if (o === 'data' || o === 'scor') return o;
    if (o === 'apropiere') return this.poateApropiere() ? 'apropiere' : 'data';
    return 'relevanta';
  });

  readonly peHarta = computed(() => this.vedere() === 'harta');

  readonly regiuni = toSignal(inject(RegiuniService).toate(), { initialValue: [] });

  readonly filtre = computed<FiltreActiuni>(() => ({
    regiuneId: this.numar(this.regiune()),
    orasId: this.numar(this.oras()),
    dataDe: this.de() || undefined,
    dataPana: this.pana() || undefined,
    ordonare: this.ordonareAleasa() === 'relevanta' ? undefined : this.ordonareAleasa(),
    pagina: this.numar(this.pagina()) ?? 1,
    dimensiunePagina: this.dimensiunePagina
  }));

  readonly orase = computed(() => {
    const regiuni = this.regiuni();
    const id = this.filtre().regiuneId;
    return id ? (regiuni.find(r => r.id === id)?.orase ?? []) : regiuni.flatMap(r => r.orase);
  });

  readonly rezultat = signal<Pagina<ActiuneSumar> | null>(null);
  readonly seIncarca = signal(false);
  readonly eroare = signal(false);

  readonly culoareMaterial = culoareMaterial;

  readonly areFiltre = computed(() => {
    const f = this.filtre();
    return !!(f.regiuneId || f.orasId || f.dataDe || f.dataPana);
  });

  readonly perioada = new FormGroup({
    de: new FormControl<Date | null>(null),
    pana: new FormControl<Date | null>(null)
  });

  constructor() {
    effect(onCleanup => {
      const f = this.filtre();
      if (this.peHarta()) {
        this.seIncarca.set(false);
        return;
      }
      this.seIncarca.set(true);
      this.eroare.set(false);
      const sub = this.actiuniService.lista(f).subscribe({
        next: r => { this.rezultat.set(r); this.seIncarca.set(false); },
        error: () => { this.eroare.set(true); this.seIncarca.set(false); }
      });
      onCleanup(() => sub.unsubscribe());
    });

    effect(() => {
      const f = this.filtre();
      this.perioada.setValue(
        { de: this.dataDin(f.dataDe), pana: this.dataDin(f.dataPana) },
        { emitEvent: false }
      );
    });

  }

  schimbaRegiunea(id: number | null): void {
    this.navigheaza({ regiune: id, oras: null, pagina: null });
  }

  schimbaOrasul(id: number | null): void {
    this.navigheaza({ oras: id, pagina: null });
  }

  aplicaPerioada(): void {
    const { de, pana } = this.perioada.getRawValue();
    if (de && pana) {
      this.navigheaza({ de: dataIso(de) ?? null, pana: dataIso(pana) ?? null, pagina: null });
    } else {
      const f = this.filtre();
      this.perioada.setValue({ de: this.dataDin(f.dataDe), pana: this.dataDin(f.dataPana) });
    }
  }

  stergePerioada(): void {
    this.navigheaza({ de: null, pana: null, pagina: null });
  }

  schimbaPagina(e: PageEvent): void {
    this.navigheaza({ pagina: e.pageIndex + 1 });
  }

  schimbaVederea(vedere: string): void {
    this.navigheaza({ vedere: vedere === 'harta' ? 'harta' : null });
  }

  schimbaOrdonarea(ordonare: OrdonareActiuni): void {
    this.navigheaza({ ordonare: ordonare === 'relevanta' ? null : ordonare, pagina: null });
  }

  reseteaza(): void {
    const pastrate: Record<string, string> = {};
    if (this.peHarta()) pastrate['vedere'] = 'harta';
    if (this.ordonareAleasa() !== 'relevanta') pastrate['ordonare'] = this.ordonareAleasa();
    this.router.navigate([], { queryParams: pastrate });
  }

  dataDin(iso?: string): Date | null {
    return iso ? new Date(iso) : null;
  }

  private navigheaza(params: Record<string, string | number | null>): void {
    this.router.navigate([], { queryParams: params, queryParamsHandling: 'merge' });
  }

  private numar(valoare?: string): number | undefined {
    const n = Number(valoare);
    return valoare && Number.isFinite(n) ? n : undefined;
  }
}
