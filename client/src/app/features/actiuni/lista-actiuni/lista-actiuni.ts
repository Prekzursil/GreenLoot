import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { Router, RouterLink } from '@angular/router';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatSelectModule } from '@angular/material/select';
import { MatDatepickerIntl, MatDatepickerModule } from '@angular/material/datepicker';
import { MatInputModule } from '@angular/material/input';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MAT_DATE_LOCALE, provideNativeDateAdapter } from '@angular/material/core';
import { MatPaginatorIntl, MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { ActiuniService } from '../../../core/api/actiuni.service';
import { ActiuniCoordonatorService } from '../../../core/api/actiuni-coordonator.service';
import { RegiuniService } from '../../../core/api/regiuni.service';
import { ActiuneSumar, FiltreActiuni, OrdonareActiuni, Pagina } from '../../../core/models/actiune';
import { culoareMaterial, dataIso } from '../../../core/util/materiale';
import { PaginatorRo } from '../../../core/util/paginator-ro';
import { SelectorDateRo } from '../../../core/util/selector-date-ro';
import { HartaActiuni } from '../harta-actiuni/harta-actiuni';
import { AuthService } from '../../../core/auth/auth.service';
import { InsignaRang } from '../../../shared/insigna-rang/insigna-rang';
import { CoordonatoriApreciati } from './coordonatori-apreciati/coordonatori-apreciati';

@Component({
  selector: 'app-lista-actiuni',
  // paginatorul în română; e oferit aici (singurul ecran cu paginator), nu în rădăcină,
  // ca @angular/material/paginator să se încarce odată cu acest ecran.
  // La fel calendarul: adaptorul de date și limbajul lui sunt oferite tot aici (singurul ecran
  // cu selector de date), ca @angular/material/core să nu se încarce la deschiderea oricărei pagini
  providers: [
    { provide: MatPaginatorIntl, useClass: PaginatorRo },
    ...provideNativeDateAdapter(),
    { provide: MAT_DATE_LOCALE, useValue: 'ro-RO' },
    // numele butoanelor calendarului (limba dată mai sus nu le cuprinde)
    { provide: MatDatepickerIntl, useClass: SelectorDateRo }
  ],
  imports: [
    DatePipe, RouterLink, ReactiveFormsModule,
    MatCardModule, MatFormFieldModule, MatSelectModule, MatDatepickerModule, MatInputModule,
    MatButtonModule, MatIconModule, MatPaginatorModule, MatProgressBarModule,
    MatButtonToggleModule, MatCheckboxModule, HartaActiuni, InsignaRang, CoordonatoriApreciati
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
  // cele două filtre din CF-V02: materialul după id, iar locurile libere ca 1 (lipsă = fals)
  readonly material = input<string>();
  readonly locuriLibere = input<string>();

  private readonly auth = inject(AuthService);

  // apropierea se calculează față de orașul din cont, deci doar pentru utilizatorii logați
  readonly poateApropiere = this.auth.esteLogat;

  // secțiunea „Coordonatori apreciați în regiunea ta” e doar pentru voluntarul logat
  readonly esteVoluntar = computed(() => this.auth.rol() === 'VOLUNTAR');

  readonly ordonareAleasa = computed<OrdonareActiuni>(() => {
    const o = this.ordonare();
    if (o === 'data' || o === 'scor') return o;
    if (o === 'apropiere') return this.poateApropiere() ? 'apropiere' : 'data';
    return 'relevanta';
  });

  readonly peHarta = computed(() => this.vedere() === 'harta');

  readonly regiuni = toSignal(inject(RegiuniService).toate(), { initialValue: [] });

  // catalogul materialelor, același ca la formularul de propunere
  readonly materiale = toSignal(inject(ActiuniCoordonatorService).materiale(), { initialValue: [] });

  readonly filtre = computed<FiltreActiuni>(() => ({
    regiuneId: this.numar(this.regiune()),
    orasId: this.numar(this.oras()),
    dataDe: this.de() || undefined,
    dataPana: this.pana() || undefined,
    material: this.numar(this.material()),
    doarLocuriLibere: this.locuriLibere() === '1',
    ordonare: this.ordonareAleasa() === 'relevanta' ? undefined : this.ordonareAleasa(),
    // serverul refuză paginile sub 1 (ex. un ?pagina=0 scris de mână), deci pornim de la prima
    pagina: Math.max(1, Math.trunc(this.numar(this.pagina()) ?? 1)),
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
    return !!(f.regiuneId || f.orasId || f.dataDe || f.dataPana || f.material || f.doarLocuriLibere);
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

  schimbaMaterialul(id: number | null): void {
    this.navigheaza({ material: id, pagina: null });
  }

  schimbaLocurileLibere(doar: boolean): void {
    this.navigheaza({ locuriLibere: doar ? '1' : null, pagina: null });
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

  // un id sau un număr de pagină din adresă: doar numere întregi pozitive. Orice altceva (0, negativ,
  // zecimal, text) e lipsă, ca o valoare scrisă de mână să nu aducă un 400 de la server peste toată lista.
  private numar(valoare?: string): number | undefined {
    const n = Number(valoare);
    return valoare && Number.isInteger(n) && n >= 1 ? n : undefined;
  }
}
