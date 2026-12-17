import { Injectable } from '@angular/core';
import { MatDatepickerIntl } from '@angular/material/datepicker';

// Numele butoanelor selectorului de date. Limba dată prin MAT_DATE_LOCALE aduce lunile, zilele și
// numele zilelor din calendar; textele de mai jos sunt ale bibliotecii și, fără această clasă,
// rămân în engleză ("Open calendar", "Previous month"...) pentru cititoarele de ecran.
@Injectable()
export class SelectorDateRo extends MatDatepickerIntl {
  override calendarLabel = 'Calendar';
  override openCalendarLabel = 'Deschide calendarul';
  override closeCalendarLabel = 'Închide calendarul';
  override prevMonthLabel = 'Luna anterioară';
  override nextMonthLabel = 'Luna următoare';
  override prevYearLabel = 'Anul anterior';
  override nextYearLabel = 'Anul următor';
  override prevMultiYearLabel = 'Primii 24 de ani';
  override nextMultiYearLabel = 'Următorii 24 de ani';
  override switchToMonthViewLabel = 'Alege data';
  override switchToMultiYearViewLabel = 'Alege luna și anul';
  override startDateLabel = 'Data de început';
  override endDateLabel = 'Data de sfârșit';
}
