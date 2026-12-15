import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatCardModule } from '@angular/material/card';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { RouterLink } from '@angular/router';
import { IstoricService } from '../../core/api/istoric.service';
import { Istoric as DateIstoric, ParticipareIstoric } from '../../core/models/istoric';
import { mesajEroare } from '../../core/util/erori-api';

@Component({
  selector: 'app-istoric',
  imports: [DatePipe, DecimalPipe, RouterLink, MatButtonModule, MatCardModule, MatProgressBarModule],
  templateUrl: './istoric.html',
  styleUrl: './istoric.scss'
})
export class Istoric implements OnInit {
  private readonly api = inject(IstoricService);

  protected readonly date = signal<DateIstoric | null>(null);
  protected readonly eroare = signal<string | null>(null);
  protected readonly stele = [1, 2, 3, 4, 5];

  ngOnInit(): void {
    this.incarca();
  }

  protected incarca(): void {
    this.eroare.set(null);
    this.date.set(null);
    this.api.istoric().subscribe({
      next: d => this.date.set(d),
      error: (e: HttpErrorResponse) => this.eroare.set(mesajEroare(e))
    });
  }

  // „Participare 77 · Explorator 15 · Evaluare 5”
  protected detalii(p: ParticipareIstoric): string {
    return p.detalii.map(d => `${d.eticheta} ${d.xp > 0 ? '' : '−'}${Math.abs(d.xp)}`).join(' · ');
  }
}
