import { DatePipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { filter, finalize } from 'rxjs';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import { PanouCoordonatorService } from '../../../core/api/panou-coordonator.service';
import { ActiuneCoordonator, MotivAnulare, StatusActiuneCoordonator } from '../../../core/models/panou-coordonator';
import { mesajEroare } from '../../../core/util/erori-api';
import { AnulareDialog, DateAnulare } from './anulare-dialog';
import { AnuntDialog, DateAnunt } from './anunt-dialog';
import { mesajAnuntTrimis } from './anunt-logica';
import { ETICHETE_MOTIV_ANULARE, ETICHETE_STATUS } from './etichete';
import { ScorCoordonatorCaseta } from './scor-coordonator';

const STATUSURI_INCHEIATE: StatusActiuneCoordonator[] = ['NEVALIDATA', 'VALIDATA', 'ANULATA'];

@Component({
  selector: 'app-panou-coordonator',
  imports: [DatePipe, RouterLink, MatButtonModule, MatCardModule, MatIconModule, MatProgressBarModule, ScorCoordonatorCaseta],
  templateUrl: './panou.html',
  styleUrl: './panou.scss'
})
export class PanouCoordonator implements OnInit {
  private readonly panou = inject(PanouCoordonatorService);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);

  protected readonly etichetaStatus = ETICHETE_STATUS;
  protected readonly etichetaMotiv = ETICHETE_MOTIV_ANULARE;

  private readonly actiuni = signal<ActiuneCoordonator[]>([]);
  protected readonly sectiuni = computed(() => [
    {
      titlu: 'Active',
      actiuni: this.actiuni().filter(a => !STATUSURI_INCHEIATE.includes(a.status)),
      gol: 'Nu ai acțiuni active. Propune una cu „Acțiune nouă”.'
    },
    {
      titlu: 'Încheiate',
      actiuni: this.actiuni().filter(a => STATUSURI_INCHEIATE.includes(a.status)),
      gol: 'Nu ai încă acțiuni încheiate.'
    }
  ]);

  protected readonly seIncarca = signal(true);
  protected readonly eroare = signal<string | null>(null);
  protected readonly inLucru = signal<string | null>(null);

  ngOnInit(): void {
    this.incarca();
  }

  private readonly casetaScor = viewChild(ScorCoordonatorCaseta);

  protected incarca(): void {
    this.eroare.set(null);
    // o anulare poate schimba scorul (anulările tardive intră în promptitudine)
    this.casetaScor()?.reincarca();
    this.panou.actiuni()
      .pipe(finalize(() => this.seIncarca.set(false)))
      .subscribe({
        next: lista => this.actiuni.set(lista),
        error: e => this.eroare.set(mesajEroare(e))
      });
  }

  protected anuleaza(a: ActiuneCoordonator): void {
    if (this.inLucru()) return;

    this.dialog
      .open<AnulareDialog, DateAnulare, MotivAnulare>(AnulareDialog, {
        data: { titlu: a.titlu, nrInscrisi: a.nrInscrisi },
        width: '480px',
        maxWidth: '95vw'
      })
      .afterClosed()
      .pipe(filter((motiv): motiv is MotivAnulare => !!motiv))
      .subscribe(motiv => {
        this.inLucru.set(a.id);
        this.panou.anuleaza(a.id, motiv)
          .pipe(finalize(() => this.inLucru.set(null)))
          .subscribe({
            next: r => {
              this.snackBar.open(r.mesaj, 'OK', { duration: 4000 });
              this.incarca();
            },
            error: e => {
              this.snackBar.open(mesajEroare(e), 'OK', { duration: 6000 });
              this.incarca();
            }
          });
      });
  }

  // anunț către voluntarii înscriși la o acțiune aprobată (CF-C08); dialogul trimite anunțul
  // și întoarce câți voluntari au primit notificarea, iar erorile serverului le arată sub câmp
  protected anunta(a: ActiuneCoordonator): void {
    this.dialog
      .open<AnuntDialog, DateAnunt, number>(AnuntDialog, {
        data: { actiuneId: a.id, titlu: a.titlu, nrInscrisi: a.nrInscrisi },
        width: '520px',
        maxWidth: '95vw'
      })
      .afterClosed()
      .pipe(filter((n): n is number => typeof n === 'number'))
      .subscribe(n => this.snackBar.open(mesajAnuntTrimis(n), 'OK', { duration: 5000 }));
  }
}
