import { Injectable, inject } from '@angular/core';
import { Location } from '@angular/common';
import { NavigationEnd, Router } from '@angular/router';
import { filter } from 'rxjs';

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
