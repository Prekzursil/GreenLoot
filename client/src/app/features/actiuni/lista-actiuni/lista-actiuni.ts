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
import { ActiuniService } from '../../../core/api/actiuni.service';
import { RegiuniService } from '../../../core/api/regiuni.service';
import { ActiuneSumar, FiltreActiuni, Pagina } from '../../../core/models/actiune';
import { culoareMaterial, dataIso } from '../../../core/util/materiale';

// W02 – lista acțiunilor, cu filtre păstrate în URL (tactica (a) din 3.3)
@Component({
  selector: 'app-lista-actiuni',
  imports: [
    DatePipe, RouterLink, ReactiveFormsModule,
    MatCardModule, MatFormFieldModule, MatSelectModule, MatDatepickerModule, MatInputModule,
    MatButtonModule, MatIconModule, MatPaginatorModule, MatProgressBarModule
  ],
  templateUrl: './lista-actiuni.html',
  styleUrl: './lista-actiuni.scss'
})
export class ListaActiuni {
  private readonly actiuniService = inject(ActiuniService);
  private readonly router = inject(Router);

  readonly dimensiunePagina = 6;

  // parametrii din URL (?regiune=1&oras=2&de=2026-12-01&pana=2026-12-31&pagina=2),
  // primiți automat datorită withComponentInputBinding
  readonly regiune = input<string>();
  readonly oras = input<string>();
  readonly de = input<string>();
  readonly pana = input<string>();
  readonly pagina = input<string>();

  readonly regiuni = toSignal(inject(RegiuniService).toate(), { initialValue: [] });

  readonly filtre = computed<FiltreActiuni>(() => ({
    regiuneId: this.numar(this.regiune()),
    orasId: this.numar(this.oras()),
    dataDe: this.de() || undefined,
    dataPana: this.pana() || undefined,
    pagina: this.numar(this.pagina()) ?? 1,
    dimensiunePagina: this.dimensiunePagina
  }));

  // orașele din regiunea aleasă (sau toate, dacă nu e aleasă nicio regiune)
  readonly orase = computed(() => {
    const regiuni = this.regiuni();
    const id = this.filtre().regiuneId;
    return id ? (regiuni.find(r => r.id === id)?.orase ?? []) : regiuni.flatMap(r => r.orase);
  });

  readonly rezultat = signal<Pagina<ActiuneSumar> | null>(null);
  readonly seIncarca = signal(false);
  readonly eroare = signal(false);

  readonly culoareMaterial = culoareMaterial;

  // există cel puțin un filtru activ (pentru butonul „Resetează filtrele”)
  readonly areFiltre = computed(() => {
    const f = this.filtre();
    return !!(f.regiuneId || f.orasId || f.dataDe || f.dataPana);
  });

  // intervalul din calendar; se aplică doar când are ambele capete (sau e golit)
  readonly perioada = new FormGroup({
    de: new FormControl<Date | null>(null),
    pana: new FormControl<Date | null>(null)
  });

  constructor() {
    // la fiecare schimbare de filtre se cer din nou acțiunile
    effect(onCleanup => {
      const f = this.filtre();
      this.seIncarca.set(true);
      this.eroare.set(false);
      const sub = this.actiuniService.lista(f).subscribe({
        next: r => { this.rezultat.set(r); this.seIncarca.set(false); },
        error: () => { this.eroare.set(true); this.seIncarca.set(false); }
      });
      onCleanup(() => sub.unsubscribe());
    });

    // când se schimbă URL-ul (inclusiv la înapoi / înainte), calendarul arată perioada din URL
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

  // se apelează când se închide calendarul: perioada se aplică doar dacă are ambele capete,
  // altfel calendarul revine la perioada din URL (ceilalți filtri rămân neatinși)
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

  reseteaza(): void {
    this.router.navigate([], { queryParams: {} });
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
