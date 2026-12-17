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

  // crește la încheierea sesiunii, ca să fie ignorate răspunsurile plecate înainte de logout
  private generatie = 0;

  incarca(max = 20): Observable<ListaNotificari> {
    const generatie = this.generatie;
    return this.http.get<ListaNotificari>('/api/eu/notificari', { params: { max } }).pipe(
      tap(l => {
        if (generatie !== this.generatie) return;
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

  // apelat de AuthService.iesire(), singura funcție de logout
  goleste(): void {
    this.generatie++;
    this.necitite.set(0);
    this.elemente.set([]);
  }
}
