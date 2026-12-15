import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { ListaNotificari, Notificare } from '../models/notificare';

// Starea clopoțelului. Se reîncarcă la navigare (raport, 4: fără SignalR).
@Injectable({ providedIn: 'root' })
export class NotificariService {
  private readonly http = inject(HttpClient);

  readonly necitite = signal(0);
  readonly elemente = signal<Notificare[]>([]);

  incarca(max = 20): Observable<ListaNotificari> {
    return this.http.get<ListaNotificari>('/api/eu/notificari', { params: { max } }).pipe(
      tap(l => {
        this.necitite.set(l.necitite);
        this.elemente.set(l.elemente);
      })
    );
  }

  marcheazaCitita(n: Notificare): Observable<void> {
    return this.http.post<void>(`/api/eu/notificari/${n.id}/citita`, {}).pipe(
      tap(() => {
        if (n.citita) return;
        this.elemente.update(es => es.map(e => (e.id === n.id ? { ...e, citita: true } : e)));
        this.necitite.update(x => Math.max(0, x - 1));
      })
    );
  }

  marcheazaToateCitite(): Observable<void> {
    return this.http.post<void>('/api/eu/notificari/citite', {}).pipe(
      tap(() => {
        this.elemente.update(es => es.map(e => ({ ...e, citita: true })));
        this.necitite.set(0);
      })
    );
  }

  goleste(): void {
    this.necitite.set(0);
    this.elemente.set([]);
  }
}
