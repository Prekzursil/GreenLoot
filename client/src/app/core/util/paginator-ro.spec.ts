import { describe, expect, it } from 'vitest';
import { PaginatorRo } from './paginator-ro';

describe('PaginatorRo', () => {
  const paginator = new PaginatorRo();

  it('are etichetele în română', () => {
    expect(paginator.itemsPerPageLabel).toBe('Pe pagină:');
    expect(paginator.nextPageLabel).toBe('Pagina următoare');
    expect(paginator.previousPageLabel).toBe('Pagina anterioară');
    expect(paginator.firstPageLabel).toBe('Prima pagină');
    expect(paginator.lastPageLabel).toBe('Ultima pagină');
  });

  it('arată intervalul paginii și totalul', () => {
    expect(paginator.getRangeLabel(0, 6, 21)).toBe('1 – 6 din 21');
    expect(paginator.getRangeLabel(1, 6, 21)).toBe('7 – 12 din 21');
    expect(paginator.getRangeLabel(3, 6, 21)).toBe('19 – 21 din 21');
  });

  it('nu trece peste total la ultima pagină', () => {
    expect(paginator.getRangeLabel(2, 10, 25)).toBe('21 – 25 din 25');
  });

  it('arată zero când nu sunt elemente', () => {
    expect(paginator.getRangeLabel(0, 6, 0)).toBe('0 din 0');
  });
});
