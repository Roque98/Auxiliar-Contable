import { describe, expect, it } from 'vitest';
import { ObligacionFiscalDto } from '../concentrado/concentrado.service';
import { agrupar, columnasDelPapel, filasDelPapel, polizasDeLaFactura, vistasQueAplican } from './grupos';
import { RenglonContableDto } from '../sistema/bitacora-fiscal.service';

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

describe('pólizas de una factura', () => {
  const r = (mes: number, tipo: string, numero: number, debe: number, haber: number) =>
    ({ mes, tipo, numero, fecha: `2027-0${mes}-10`, concepto: 'Venta', cuenta: '401.01', nombre: 'Ventas', debe, haber } as RenglonContableDto);

  it('junta los cargos y abonos por póliza y suma cada lado', () => {
    const p = polizasDeLaFactura([r(3, 'Ingresos', 1001, 116, 0), r(3, 'Ingresos', 1001, 0, 100), r(3, 'Ingresos', 1001, 0, 16), r(4, 'Diario', 1002, 10, 10)]);
    expect(p.length).toBe(2);
    expect(p[0]).toMatchObject({ tipo: 'Ingresos', numero: 1001, debe: 116, haber: 116 });
    expect(p[0].renglones.length).toBe(3);
    expect(p[1].clave).toBe('4-Diario-1002');
  });
});

describe('pestañas y columnas del papel', () => {
  it('solo salen las pestañas de los impuestos que le aplican', () => {
    expect(vistasQueAplican(['isr', 'iva', 'ret_iva']).map(v => v.clave)).toEqual(['resumen', 'papel', 'informativo', 'isr', 'iva']);
  });

  it('acumulativo ve de enero al mes; definitivo solo el mes', () => {
    expect(columnasDelPapel(true, 3)).toEqual([0, 1, 2]);
    expect(columnasDelPapel(false, 3)).toEqual([2]);
  });
});

describe('papel del mes para descargar', () => {
  it('pone el total de cada renglón y luego sus facturas', () => {
    const f = { uuid: 'U', fecha: '2027-03-01', rfc: 'XAXX010101000', nombre: 'Cliente', concepto: 'Venta', total: 116, importe: 100, estado: 'cobrada' };
    const filas = filasDelPapel({ ingresos: [{ clave: 'facturados', titulo: 'Facturados', descripcion: '', importe: 100, facturas: [f] }], egresos: [] });
    expect(filas.length).toBe(3);
    expect(filas[1]).toEqual(['Ingresos', 'Facturados', '', '', '', '', '', '100.00', '', '']);
    expect(filas[2][6]).toBe('U');
  });
});
