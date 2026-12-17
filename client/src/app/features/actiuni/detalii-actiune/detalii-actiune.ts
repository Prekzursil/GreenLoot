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
import { MatDialog } from '@angular/material/dialog';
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
import { mesajConfirmareRetragere, mesajRetragere } from '../../../core/util/retragere';
import { InsignaRang } from '../../../shared/insigna-rang/insigna-rang';
import { cereConfirmare } from '../../../shared/confirmare-dialog/confirmare-dialog';

@Component({
  selector: 'app-detalii-actiune',
  imports: [
    DatePipe, RouterLink,
    MatCardModule, MatButtonModule, MatIconModule, MatDividerModule,
    MatProgressBarModule, MatSnackBarModule, InsignaRang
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
  private readonly dialog = inject(MatDialog);
  private readonly inscrieriService = inject(InscrieriService);

  protected readonly seTrimite = signal(false);

  protected readonly suntInscris = computed(
    () => this.actiune()?.statusInscriereMea === 'INSCRIS'
  );

  readonly slug = input.required<string>();

  readonly actiune = signal<ActiuneDetalii | null>(null);
  readonly seIncarca = signal(true);
  readonly negasita = signal(false);
  readonly eroare = signal(false);

  readonly culoareMaterial = culoareMaterial;

  readonly durataOre = computed(() => {
    const a = this.actiune();
    if (!a) return 0;
    const ore = (new Date(a.sfarsit).getTime() - new Date(a.inceput).getTime()) / 3_600_000;
    return Math.round(ore * 10) / 10;
  });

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

    // retragerea e ireversibilă: confirmarea într-un dialog, nu în confirm() al browserului.
    // Butoanele paginii stau blocate cât timp dialogul e deschis.
    this.seTrimite.set(true);
    cereConfirmare(this.dialog, {
      titlu: 'Retrage-te din acțiune',
      subiect: a.titlu,
      mesaj: mesajConfirmareRetragere(a.inceput),
      etichetaConfirmare: 'Retrage-te'
    }).subscribe(confirma => {
      if (!confirma) {
        this.seTrimite.set(false);
        return;
      }

      this.inscrieriService
        .retrage(a.id)
        .pipe(finalize(() => this.seTrimite.set(false)))
        .subscribe({
          next: (r) => {
            this.aplicaRaspuns(r);
            // mesajul unei retrageri târzie e mai lung, deci stă mai mult pe ecran
            const durata = r.retragereTarzie ? 9000 : 4000;
            this.snackBar.open(mesajRetragere(r.retragereTarzie), 'OK', { duration: durata });
          },
          error: (e: HttpErrorResponse) => this.laEroare(e)
        });
    });
  }

  private aplicaRaspuns(r: RaspunsInscriere): void {
    this.actiune.update((a) =>
      a ? { ...a, locuriLibere: r.locuriLibere, statusInscriereMea: r.statusInscriere } : a
    );
  }

  private laEroare(e: HttpErrorResponse): void {
    this.snackBar.open(mesajEroare(e), 'OK', { duration: 6000 });

    // acțiune plină sau interval suprapus (400) și dublă înscriere (409): starea acțiunii de pe
    // pagină s-a putut schimba între timp, deci se recitește
    if (e.status === 400 || e.status === 409) {
      this.actiuniService.detalii(this.slug()).subscribe((a) => this.actiune.set(a));
    }
  }
}
