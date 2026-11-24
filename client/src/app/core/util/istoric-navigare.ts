import { Injectable, inject } from '@angular/core';
import { Location } from '@angular/common';
import { NavigationEnd, Router } from '@angular/router';
import { filter } from 'rxjs';

// „Înapoi” care păstrează filtrele din listă: dacă utilizatorul a venit dintr-o pagină a aplicației,
// se întoarce acolo (cu URL-ul și filtrele ei); dacă a deschis direct un link, merge la pagina dată.
@Injectable({ providedIn: 'root' })
export class IstoricNavigare {
  private readonly router = inject(Router);
  private readonly location = inject(Location);
  private navigari = 0;

  constructor() {
    this.router.events
      .pipe(filter(e => e instanceof NavigationEnd))
      .subscribe(() => this.navigari++);
  }

  inapoi(implicit: string = '/'): void {
    if (this.navigari > 1) {
      this.location.back();
    } else {
      this.router.navigateByUrl(implicit);
    }
  }
}
