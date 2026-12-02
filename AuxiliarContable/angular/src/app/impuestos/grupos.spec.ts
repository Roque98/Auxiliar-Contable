import { describe, expect, it } from 'vitest';
import { ObligacionFiscalDto } from '../concentrado/concentrado.service';
import { agrupar } from './grupos';

const o = (clave: string, nivel: 'federal' | 'estatal' = 'federal') => ({ clave, nivel } as ObligacionFiscalDto);

describe('impuestos por pagar', () => {
  it('agrupa solo las que le aplican: propios, retenciones, seguridad social y estatales', () => {
    const g = agrupar([o('iva'), o('isr'), o('ret_iva'), o('imss'), o('isn', 'estatal'), o('nueva')]);
    expect(g.map(x => [x.clave, x.obligaciones.map(y => y.clave)])).toEqual([
      ['propios', ['isr', 'iva']],
      ['retenciones', ['ret_iva']],
      ['seguridad', ['imss']],
      ['otras', ['nueva']],
      ['estatales', ['isn']],
    ]);
  });

  it('sin retenciones ni trabajadores no salen esos grupos', () => {
    expect(agrupar([o('isr'), o('iva')]).map(x => x.clave)).toEqual(['propios']);
  });
});
