import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Observable, filter, finalize, forkJoin } from 'rxjs';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatDialog } from '@angular/material/dialog';
import { MatExpansionModule } from '@angular/material/expansion';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTabsModule } from '@angular/material/tabs';
import { ModerareService } from '../../../core/api/moderare.service';
import {
  ActiuneNevalidata,
  ActiunePropusa,
  CerereCoordonatorModerare,
  RaspunsModerare
} from '../../../core/models/moderare';
import { mesajEroare } from '../../../core/util/erori-api';
import { cereConfirmare } from '../../../shared/confirmare-dialog/confirmare-dialog';
import { DateRespingere, RespingereDialog } from './respingere-dialog';

@Component({
  selector: 'app-moderare',
  imports: [
    DatePipe,
    RouterLink,
    MatButtonModule,
    MatCardModule,
    MatExpansionModule,
    MatIconModule,
    MatProgressBarModule,
    MatTabsModule
  ],
  templateUrl: './moderare.html',
  styleUrl: './moderare.scss'
})
export class Moderare implements OnInit {
  private readonly moderare = inject(ModerareService);
  private readonly dialog = inject(MatDialog);
  private readonly snackBar = inject(MatSnackBar);

  protected readonly cereri = signal<CerereCoordonatorModerare[]>([]);
  protected readonly propuse = signal<ActiunePropusa[]>([]);
  protected readonly nevalidate = signal<ActiuneNevalidata[]>([]);

  protected readonly seIncarca = signal(true);
  protected readonly eroare = signal<string | null>(null);
  protected readonly inLucru = signal<string | null>(null);

  ngOnInit(): void {
    this.incarca();
  }

  protected incarca(): void {
    this.eroare.set(null);
    forkJoin({
      cereri: this.moderare.cereriCoordonator(),
      propuse: this.moderare.actiuniPropuse(),
      nevalidate: this.moderare.actiuniNevalidate()
    })
      .pipe(finalize(() => this.seIncarca.set(false)))
      .subscribe({
        next: d => {
          this.cereri.set(d.cereri);
          this.propuse.set(d.propuse);
          this.nevalidate.set(d.nevalidate);
        },
        error: e => this.eroare.set(mesajEroare(e))
      });
  }

  protected aInceput(a: ActiunePropusa): boolean {
    return new Date(a.inceput).getTime() <= Date.now();
  }

  protected aprobaCoordonator(c: CerereCoordonatorModerare): void {
    if (this.inLucru()) return;

    // aprobarea nu se poate anula: confirmarea într-un dialog, nu în confirm() al browserului
    this.inLucru.set(c.utilizatorId);
    cereConfirmare(this.dialog, {
      titlu: 'Aprobă cererea de coordonator',
      subiect: `${c.prenume} ${c.nume} (${c.email})`,
      mesaj: 'Cererea va fi aprobată, iar coordonatorul se va putea autentifica.',
      etichetaConfirmare: 'Aprobă'
    }).subscribe(confirma => {
      if (!confirma) {
        this.inLucru.set(null);
        return;
      }
      this.trimiteDecizia(c.utilizatorId, this.moderare.aprobaCoordonator(c.utilizatorId));
    });
  }

  protected respingeCoordonator(c: CerereCoordonatorModerare): void {
    if (this.inLucru()) return;
    this.cereMotiv('Respinge cererea de coordonator', `${c.prenume} ${c.nume} (${c.email})`)
      .subscribe(motiv =>
        this.trimiteDecizia(c.utilizatorId, this.moderare.respingeCoordonator(c.utilizatorId, motiv)));
  }

  protected aprobaActiune(a: ActiunePropusa): void {
    if (this.inLucru()) return;

    // acțiunea devine publică: confirmarea într-un dialog, nu în confirm() al browserului
    this.inLucru.set(a.id);
    cereConfirmare(this.dialog, {
      titlu: 'Aprobă acțiunea',
      subiect: a.titlu,
      mesaj: 'Va apărea în lista publică, în rezultatele căutării și pe hartă.',
      etichetaConfirmare: 'Aprobă'
    }).subscribe(confirma => {
      if (!confirma) {
        this.inLucru.set(null);
        return;
      }
      this.trimiteDecizia(a.id, this.moderare.aprobaActiune(a.id));
    });
  }

  protected respingeActiune(a: ActiunePropusa): void {
    if (this.inLucru()) return;
    this.cereMotiv('Respinge acțiunea', a.titlu)
      .subscribe(motiv => this.trimiteDecizia(a.id, this.moderare.respingeActiune(a.id, motiv)));
  }

  private cereMotiv(titlu: string, subiect: string): Observable<string> {
    return this.dialog
      .open<RespingereDialog, DateRespingere, string>(RespingereDialog, {
        data: { titlu, subiect },
        width: '480px',
        maxWidth: '95vw'
      })
      .afterClosed()
      .pipe(filter((motiv): motiv is string => !!motiv));
  }

  // după orice răspuns lista se reîncarcă, ca să arate starea reală de pe server
  private trimiteDecizia(id: string, decizie: Observable<RaspunsModerare>): void {
    this.inLucru.set(id);
    decizie.pipe(finalize(() => this.inLucru.set(null))).subscribe({
      next: r => {
        this.snackBar.open(r.mesaj, 'OK', { duration: 4000 });
        this.incarca();
      },
      error: e => {
        this.snackBar.open(mesajEroare(e), 'OK', { duration: 6000 });
        this.incarca();
      }
    });
  }
}
