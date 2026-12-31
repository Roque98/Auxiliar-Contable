import { describe, expect, it } from 'vitest';
import { diaDe } from './dia';

describe('filtro por día de Mis facturas', () => {
  it('lee el día de la fecha de la factura', () => {
    expect(diaDe('2026-12-05')).toBe(5);
    expect(diaDe('2026-12-31T10:00:00')).toBe(31);
    expect(diaDe(null)).toBeNull();
    expect(diaDe('dic')).toBeNull();
  });
});
