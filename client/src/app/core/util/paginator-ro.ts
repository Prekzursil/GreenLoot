import { Injectable } from '@angular/core';
import { MatPaginatorIntl } from '@angular/material/paginator';

// textele paginării în română ('1 – 6 din 12')
@Injectable()
export class PaginatorRo extends MatPaginatorIntl {
  override itemsPerPageLabel = 'Pe pagină:';
  override nextPageLabel = 'Pagina următoare';
  override previousPageLabel = 'Pagina anterioară';
  override firstPageLabel = 'Prima pagină';
  override lastPageLabel = 'Ultima pagină';

  override getRangeLabel = (pagina: number, dimensiune: number, total: number): string => {
    if (total === 0) return `0 din ${total}`;
    const start = pagina * dimensiune;
    const sfarsit = Math.min(start + dimensiune, total);
    return `${start + 1} – ${sfarsit} din ${total}`;
  };
}
