import { Component, computed, inject, signal } from '@angular/core';
import { DatePipe, DecimalPipe, PercentPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { RouterLink } from '@angular/router';
import { MatCardModule } from '@angular/material/card';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatButtonModule } from '@angular/material/button';
import { ContainerSgr } from './container-sgr/container-sgr';
import { CasetaBoost } from './caseta-boost/caseta-boost';
import { PROGRES_INITIAL, ProgresVoluntar } from '../../core/models/progres';
import { InsignaVoluntar } from '../../core/models/insigna';
import { ProgresService } from '../../core/api/progres.service';
import { AuthService } from '../../core/auth/auth.service';

// ce a văzut voluntarul la ultima vizită, ținut minte în browser: sticlele, nivelul și insignele.
// Cheile sunt pe cont (id-ul utilizatorului logat), nu pe prenume.
const CHEIE_STICLE_VAZUTE = 'greenloot.sticleVazute.';
const CHEIE_NIVEL_VAZUT = 'greenloot.nivelVazut.';
const CHEIE_INSIGNE_VAZUTE = 'greenloot.insigneVazute.';

// simbolul fiecărei insigne; „Specialist” are culoarea materialului (3.5.5)
const SIMBOLURI: Record<string, string> = {
  PRIMUL_PAS: '🌱',
  EXPLORATOR: '🧭',
  FIDEL: '📅',
  NEOBOSIT: '💪',
  APRECIAT: '⭐',
  DE_INCREDERE: '🦉',
  ZIUA_CURATENIEI: '🌰'
};
const CULORI_MATERIAL: Record<string, string> = {
  SPECIALIST_1: '#F2C94C',
  SPECIALIST_2: '#2F80ED',
  SPECIALIST_3: '#27AE60',
  SPECIALIST_4: '#9E9E9E',
  SPECIALIST_5: '#8D6E63'
};

@Component({
  selector: 'app-containerul-meu',
  imports: [DatePipe, DecimalPipe, PercentPipe, RouterLink, MatCardModule, MatProgressBarModule, MatButtonModule, ContainerSgr, CasetaBoost],
  templateUrl: './containerul-meu.html',
  styleUrl: './containerul-meu.scss'
})
export class ContainerulMeu {
  private readonly api = inject(ProgresService);
  private readonly auth = inject(AuthService);

  readonly progres = signal<ProgresVoluntar>(PROGRES_INITIAL);
  readonly sticleNoi = signal(0);
  readonly golire = signal(false);
  readonly inainte = signal(0);
  readonly nivelNou = signal(false);
  readonly stare = signal<'incarcare' | 'gata' | 'eroare'>('incarcare');
  readonly mesajEroare = signal('');

  readonly insigne = signal<InsignaVoluntar[]>([]);
  readonly insigneNoi = signal<ReadonlySet<string>>(new Set());
  readonly nrObtinute = computed(() => this.insigne().filter(i => i.obtinuta).length);

  readonly procent = computed(() => {
    const p = this.progres();
    return Math.round((100 * p.sticleInContainer) / Math.max(1, p.capacitate));
  });

  readonly sticleRamase = computed(() => {
    const p = this.progres();
    return Math.max(0, p.capacitate - p.sticleInContainer);
  });

  // XP-ul care mai lipsește până la nivelul următor (null la nivelul maxim)
  readonly xpLipsa = computed(() => {
    const p = this.progres();
    return p.xpNivelUrmator == null ? null : Math.max(0, p.xpNivelUrmator - p.xp);
  });

  // progresul în nivelul curent, pentru bara de nivel
  readonly procentNivel = computed(() => {
    const p = this.progres();
    if (p.xpNivelUrmator == null) {
      return 100;
    }
    const start = p.xpNivelCurent ?? 0;
    return Math.round((100 * (p.xp - start)) / Math.max(1, p.xpNivelUrmator - start));
  });

  readonly etape = [
    { cod: 'umplere', text: 'se umple' },
    { cod: 'crapa', text: 'geamul crapă' },
    { cod: 'perdea', text: 'perdeaua' },
    { cod: 'tub', text: 'BOING! tubul se golește' },
    { cod: 'gol', text: 'gol, de la capăt' }
  ];

  constructor() {
    this.api.progres().subscribe({
      next: p => {
        this.pregatesteAnimatia(p);
        this.progres.set(p);
        this.stare.set('gata');
        this.incarcaInsigne();
      },
      error: (e: HttpErrorResponse) => {
        this.stare.set('eroare');
        this.mesajEroare.set(
          e.status === 401 ? 'Autentifică-te ca voluntar ca să-ți vezi containerul.'
            : e.status === 403 ? 'Containerul SGR este doar pentru voluntari.'
              : 'Nu am putut încărca progresul. Încearcă din nou peste câteva momente.');
      }
    });
  }

  simbol(i: InsignaVoluntar): string {
    return SIMBOLURI[i.cod] ?? '♻️';
  }

  culoare(i: InsignaVoluntar): string | null {
    return CULORI_MATERIAL[i.cod] ?? null;
  }

  ascundeNivelNou(): void {
    this.nivelNou.set(false);
  }

  // Sticlele primite de la ultima vizită cad animat; dacă între timp containerul s-a umplut,
  // se umple până sus, se golește și apoi cad sticlele de după golire.
  // La prima vizită cad sticlele de la ultima participare validată.
  private pregatesteAnimatia(p: ProgresVoluntar): void {
    const vazute = this.citeste(CHEIE_STICLE_VAZUTE);
    this.scrie(CHEIE_STICLE_VAZUTE, String(p.sticleTotal));

    const nivelVazut = this.citeste(CHEIE_NIVEL_VAZUT);
    this.scrie(CHEIE_NIVEL_VAZUT, String(p.nivel));
    this.nivelNou.set(nivelVazut !== null && p.nivel > Number(nivelVazut));

    if (vazute === undefined) {
      // browserul nu permite stocarea (de ex. mod privat): fără animație
      return;
    }

    const cap = Math.max(1, p.capacitate);
    const totalInainte = vazute === null
      ? p.sticleTotal - (p.ultimeleSticle[0]?.sticle ?? 0)
      : Number(vazute);
    const inainte = Math.min(Math.max(0, totalInainte), p.sticleTotal);

    if (Math.floor(inainte / cap) < Math.floor(p.sticleTotal / cap)) {
      this.golire.set(true);
      this.inainte.set(inainte % cap);
      this.sticleNoi.set(p.sticleInContainer);
    } else {
      this.sticleNoi.set(Math.min(p.sticleTotal - inainte, p.sticleInContainer));
    }
  }

  private incarcaInsigne(): void {
    this.api.insigne().subscribe({
      next: lista => {
        const obtinute = lista.filter(i => i.obtinuta).map(i => i.cod);
        const vazute = this.citeste(CHEIE_INSIGNE_VAZUTE);
        this.scrie(CHEIE_INSIGNE_VAZUTE, JSON.stringify(obtinute));

        // la prima vizită nu marcăm nimic ca nou
        if (vazute) {
          try {
            const vechi = new Set<string>(JSON.parse(vazute));
            this.insigneNoi.set(new Set(obtinute.filter(c => !vechi.has(c))));
          } catch {
            // valoare stricată în browser: o ignorăm, data viitoare e rescrisă
          }
        }
        this.insigne.set(lista);
      },
      // insignele sunt un plus: dacă nu se încarcă, restul paginii rămâne
      error: () => this.insigne.set([])
    });
  }

  // Starea e ținută pe cont: la cheie se adaugă id-ul utilizatorului logat, ca să nu se amestece
  // între doi voluntari cu același prenume (pe prenume se ținea până acum).
  // null = cheia nu există; undefined = browserul nu permite stocarea sau nu știm încă utilizatorul
  private citeste(cheie: string): string | null | undefined {
    const id = this.auth.utilizator()?.id;
    if (!id) return undefined;
    try {
      return localStorage.getItem(cheie + id);
    } catch {
      return undefined;
    }
  }

  private scrie(cheie: string, valoare: string): void {
    const id = this.auth.utilizator()?.id;
    if (!id) return;
    try {
      localStorage.setItem(cheie + id, valoare);
    } catch {
      // fără stocare: animațiile și marcajele „nou” nu mai apar, restul paginii merge
    }
  }
}
