import { By } from '@angular/platform-browser';
import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { provideRouter } from '@angular/router';
import {
  DateAdapter,
  MAT_DATE_FORMATS,
  MAT_DATE_LOCALE,
  NativeDateAdapter,
  provideNativeDateAdapter
} from '@angular/material/core';
import { MatDatepickerIntl, MatDatepickerModule, MatDateRangePicker } from '@angular/material/datepicker';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { ListaActiuni } from './lista-actiuni';
import { SelectorDateRo } from '../../../core/util/selector-date-ro';

// ListaActiuni e singurul ecran cu selector de date și își oferă singură adaptorul de date
// (providers din lista-actiuni.ts), ca @angular/material/core să nu se încarce la deschiderea
// oricărei pagini. Aici se verifică două lucruri: că adaptorul se găsește la componentă și că un
// astfel de adaptor ajunge și la calendarul care se deschide deasupra paginii.

describe('ListaActiuni: adaptorul de date oferit pe componentă', () => {
  // șablonul real are nevoie de hartă și de lista de acțiuni; aici contează doar injectorul componentei
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ListaActiuni],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    })
      .overrideComponent(ListaActiuni, { set: { template: '', imports: [] } })
      .compileComponents();
  });

  it('oferă calendarului un adaptor de date în română și formatele lui', async () => {
    const fixture: ComponentFixture<ListaActiuni> = TestBed.createComponent(ListaActiuni);
    await fixture.whenStable();
    fixture.detectChanges();

    const injector = fixture.debugElement.injector;
    const adaptor = injector.get(DateAdapter);
    expect(adaptor).toBeInstanceOf(NativeDateAdapter);
    // limba adaptorului se vede prin numele lunilor (câmpul „locale” e protejat)
    expect(adaptor.getMonthNames('long')[11]).toBe('decembrie');
    expect(injector.get(MAT_DATE_FORMATS).display.monthYearLabel).toBeDefined();
  });

  it('numește butoanele selectorului de date în română, nu cu numele bibliotecii', () => {
    const fixture: ComponentFixture<ListaActiuni> = TestBed.createComponent(ListaActiuni);
    fixture.detectChanges();

    const intl = fixture.debugElement.injector.get(MatDatepickerIntl);
    expect(intl).toBeInstanceOf(SelectorDateRo);
    expect(intl.openCalendarLabel).toBe('Deschide calendarul');
    expect(intl.prevMonthLabel).toBe('Luna anterioară');
    expect(intl.nextMonthLabel).toBe('Luna următoare');
  });
});

@Component({
  selector: 'gazda-selector-date',
  imports: [ReactiveFormsModule, MatFormFieldModule, MatDatepickerModule, MatInputModule],
  // aceleași oferte ca la ListaActiuni
  providers: [...provideNativeDateAdapter(), { provide: MAT_DATE_LOCALE, useValue: 'ro-RO' },
    { provide: MatDatepickerIntl, useClass: SelectorDateRo }],
  template: `
    <mat-form-field appearance="outline">
      <mat-label>Perioadă</mat-label>
      <mat-date-range-input [formGroup]="perioada" [rangePicker]="interval">
        <input matStartDate formControlName="de">
        <input matEndDate formControlName="pana">
      </mat-date-range-input>
      <mat-date-range-picker #interval />
    </mat-form-field>
  `
})
class GazdaSelectorDate {
  readonly perioada = new FormGroup({
    de: new FormControl<Date | null>(null),
    pana: new FormControl<Date | null>(null)
  });
}

describe('selectorul de date cu adaptorul pe componentă', () => {
  let fixture: ComponentFixture<GazdaSelectorDate>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [GazdaSelectorDate] }).compileComponents();
    fixture = TestBed.createComponent(GazdaSelectorDate);
    await fixture.whenStable();
    fixture.detectChanges();
  });

  it('se creează: intrările de date găsesc adaptorul la componentă', () => {
    expect(fixture.debugElement.query(By.css('mat-date-range-input'))).not.toBeNull();
  });

  it('deschide calendarul deasupra paginii, cu luna în română', () => {
    const alegator = fixture.debugElement.query(By.directive(MatDateRangePicker))
      .componentInstance as MatDateRangePicker<Date>;
    expect(alegator.opened).toBe(false);

    alegator.open();
    fixture.detectChanges();

    const calendar = document.querySelector('.mat-datepicker-content');
    expect(calendar).not.toBeNull();
    expect(alegator.opened).toBe(true);

    // eticheta lunii din antetul calendarului e scrisă de adaptorul cu limba română
    const adaptor = fixture.debugElement.injector.get(DateAdapter<Date>);
    const formate = fixture.debugElement.injector.get(MAT_DATE_FORMATS);
    const eticheta = adaptor.format(adaptor.today(), formate.display.monthYearLabel).toLocaleUpperCase();
    expect(eticheta.length).toBeGreaterThan(0);
    expect(calendar!.querySelector('.mat-calendar-header')?.textContent ?? '').toContain(eticheta);

    // butoanele de schimbare a lunii poartă numele dat aplicației, nu pe cel implicit al bibliotecii
    expect(calendar!.querySelector('button[aria-label="Luna următoare"]')).not.toBeNull();
    expect(calendar!.querySelector('button[aria-label="Previous month"]')).toBeNull();

    adaptor.setLocale('en-US');
    expect(adaptor.getMonthNames('long')[11]).toBe('December');
    adaptor.setLocale('ro-RO');
    expect(adaptor.getMonthNames('long')[11]).toBe('decembrie');
  });
});
