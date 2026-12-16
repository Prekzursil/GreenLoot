import { Component, inject } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialog, MatDialogModule } from '@angular/material/dialog';
import { Observable, map } from 'rxjs';

// datele dialogului de confirmare pentru acțiunile ireversibile
// (în locul confirm() nativ al browserului, care nu se poate stiliza și nu arată ca restul aplicației)
export interface DateConfirmare {
  // ce urmează să se întâmple, ex. „Aprobă acțiunea”
  titlu: string;
  // asupra cui sau a ce: titlul acțiunii, numele persoanei
  subiect?: string;
  // consecința și întrebarea
  mesaj: string;
  // textul butonului de confirmare, ex. „Aprobă”
  etichetaConfirmare: string;
}

@Component({
  selector: 'app-confirmare-dialog',
  imports: [MatDialogModule, MatButtonModule],
  template: `
    <h2 mat-dialog-title>{{ date.titlu }}</h2>
    <mat-dialog-content>
      @if (date.subiect) {
        <p class="subiect">{{ date.subiect }}</p>
      }
      <p class="mesaj">{{ date.mesaj }}</p>
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" mat-dialog-close>Renunță</button>
      <button mat-flat-button type="button" [mat-dialog-close]="true">{{ date.etichetaConfirmare }}</button>
    </mat-dialog-actions>
  `,
  styles: `
    :host {
      display: block;
      --mat-sys-primary: var(--gl-culoare-principala);
      --mat-sys-on-primary: #fff;
    }

    .subiect {
      margin: 0 0 12px;
      font-weight: 500;
    }

    .mesaj {
      margin: 0;
    }
  `
})
export class ConfirmareDialog {
  protected readonly date = inject<DateConfirmare>(MAT_DIALOG_DATA);
}

// deschide confirmarea și întoarce true doar când utilizatorul a confirmat
// (butonul „Renunță”, Escape și clickul în afara dialogului întorc false)
export function cereConfirmare(dialog: MatDialog, date: DateConfirmare): Observable<boolean> {
  return dialog
    .open<ConfirmareDialog, DateConfirmare, boolean>(ConfirmareDialog, {
      data: date,
      width: '480px',
      maxWidth: '95vw'
    })
    .afterClosed()
    .pipe(map(rezultat => rezultat === true));
}
