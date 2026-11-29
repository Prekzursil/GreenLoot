import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { DatePipe } from '@angular/common';
import { Router, RouterLink } from '@angular/router';
import { Title } from '@angular/platform-browser';
import { Clipboard } from '@angular/cdk/clipboard';
import { MatCardModule } from '@angular/material/card';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatDividerModule } from '@angular/material/divider';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar, MatSnackBarModule } from '@angular/material/snack-bar';
import { ActiuniService } from '../../../core/api/actiuni.service';
import { ActiuneDetalii } from '../../../core/models/actiune';
import { culoareMaterial } from '../../../core/util/materiale';
import { IstoricNavigare } from '../../../core/util/istoric-navigare';
import { HttpErrorResponse } from '@angular/common/http';
import { finalize } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { InscrieriService } from '../../../core/api/inscrieri.service';
import { RaspunsInscriere } from '../../../core/models/inscriere';
import { mesajEroare } from '../../../core/util/erori-api';
import { mesajConfirmareRetragere } from '../../../core/util/retragere';

// W03 – pagina unei acțiuni, deschisă din listă sau din linkul direct /a/{slug} (accesibilă și fără cont)
@Component({
  selector: 'app-detalii-actiune',
  imports: [
    DatePipe, RouterLink,
    MatCardModule, MatButtonModule, MatIconModule, MatDividerModule,
    MatProgressBarModule, MatSnackBarModule
  ],
  templateUrl: './detalii-actiune.html',
  styleUrl: './detalii-actiune.scss'
})
export class DetaliiActiune {
  private readonly actiuniService = inject(ActiuniService);
  private readonly titlu = inject(Title);
  private readonly clipboard = inject(Clipboard);
  private readonly snackBar = inject(MatSnackBar);
  protected readonly istoric = inject(IstoricNavigare);
  protected readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly inscrieriService = inject(InscrieriService);

  // true cât timp o cerere e în curs: butonul e dezactivat (fără dublu-click)
  protected readonly seTrimite = signal(false);

  protected readonly suntInscris = computed(
    () => this.actiune()?.statusInscriereMea === 'INSCRIS'
  );

  // :slug din rută (withComponentInputBinding)
  readonly slug = input.required<string>();

  readonly actiune = signal<ActiuneDetalii | null>(null);
  readonly seIncarca = signal(true);
  readonly negasita = signal(false);
  readonly eroare = signal(false);

  readonly culoareMaterial = culoareMaterial;

  // durata în ore (ex. 4 sau 4,5)
  readonly durataOre = computed(() => {
    const a = this.actiune();
    if (!a) return 0;
    const ore = (new Date(a.sfarsit).getTime() - new Date(a.inceput).getTime()) / 3_600_000;
    return Math.round(ore * 10) / 10;
  });

  // acțiunea a început deja (înscrierile sunt închise)
  readonly aInceput = computed(() => {
    const a = this.actiune();
    return !!a && new Date(a.inceput).getTime() <= Date.now();
  });

  readonly linkHarta = computed(() => {
    const a = this.actiune();
    return a ? `https://www.openstreetmap.org/?mlat=${a.lat}&mlon=${a.lng}#map=16/${a.lat}/${a.lng}` : '';
  });

  constructor() {
    effect(onCleanup => {
      const slug = this.slug();
      this.seIncarca.set(true);
      this.negasita.set(false);
      this.eroare.set(false);

      const sub = this.actiuniService.detalii(slug).subscribe({
        next: a => {
          this.actiune.set(a);
          this.seIncarca.set(false);
          this.titlu.setTitle(`${a.titlu} – GreenLoot`);
        },
        error: (e: { status?: number }) => {
          this.actiune.set(null);
          this.seIncarca.set(false);
          if (e?.status === 404) this.negasita.set(true);
          else this.eroare.set(true);
        }
      });
      onCleanup(() => sub.unsubscribe());
    });
  }

  copiazaLinkul(): void {
    const link = `${window.location.origin}/a/${this.slug()}`;
    const ok = this.clipboard.copy(link);
    this.snackBar.open(ok ? 'Linkul a fost copiat.' : 'Linkul nu a putut fi copiat.', undefined, {
      duration: 2500
    });
  }
  
  protected inscrie(): void {
    // nelogat: login, apoi revenire automat pe pagina acțiunii
    if (!this.auth.esteLogat()) {
      this.router.navigate(['/autentificare'], {
        queryParams: { returnUrl: '/a/' + this.slug() }
      });
      return;
    }

    const a = this.actiune();
    if (!a || this.seTrimite()) return;

    this.seTrimite.set(true);
    this.inscrieriService
      .inscrie(a.id)
      .pipe(finalize(() => this.seTrimite.set(false)))
      .subscribe({
        next: (r) => {
          this.aplicaRaspuns(r);
          this.snackBar.open('Te-ai înscris cu succes!', 'OK', { duration: 4000 });
        },
        error: (e: HttpErrorResponse) => this.laEroare(e)
      });
  }

  protected retrage(): void {
    const a = this.actiune();
    if (!a || this.seTrimite()) return;
    if (!confirm(mesajConfirmareRetragere(a.inceput))) return;

    this.seTrimite.set(true);
    this.inscrieriService
      .retrage(a.id)
      .pipe(finalize(() => this.seTrimite.set(false)))
      .subscribe({
        next: (r) => {
          this.aplicaRaspuns(r);
          this.snackBar.open('Te-ai retras de la acțiune.', 'OK', { duration: 4000 });
        },
        error: (e: HttpErrorResponse) => this.laEroare(e)
      });
  }

  // locurile libere și butonul se actualizează din răspunsul serverului
  private aplicaRaspuns(r: RaspunsInscriere): void {
    this.actiune.update((a) =>
      a ? { ...a, locuriLibere: r.locuriLibere, statusInscriereMea: r.statusInscriere } : a
    );
  }

  private laEroare(e: HttpErrorResponse): void {
    this.snackBar.open(mesajEroare(e), 'OK', { duration: 6000 });

    // la 409 pagina avea date vechi (locuri, status): le încărcăm din nou
    if (e.status === 409) {
      this.actiuniService.detalii(this.slug()).subscribe((a) => this.actiune.set(a));
    }
  }
}
