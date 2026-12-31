import { describe, expect, it } from 'vitest';
import type { FacturaFiscalDto } from './bitacora-fiscal.service';
import { SIN_FILTROS, columnasFiscales, filtrar, proporcionDe, retencionesDe, totales } from './filtros-fiscales';

const f = (x: Partial<FacturaFiscalDto>): FacturaFiscalDto => ({
  documentoId: 'd', uuid: 'U', fecha: '2026-12-03', sentido: 'recibida', tipo: 'I', serieFolio: null, contraparteRfc: 'AAA010101AAA',
  contraparteNombre: 'Proveedor', regimenEmisor: '601', usoCfdi: 'G03', metodoPago: 'PUE', formaPago: '03', moneda: 'MXN', tipoDeCambio: 1,
  subTotal: 100, descuento: 0, total: 116, tasas: [{ tasa: '16', base: 100, iva: 16 }], baseExenta: 0, baseNoObjeto: 0, ivaRetenido: 0,
  isrRetenido: 0, ieps: 0, proporcion: 100, tratamientos: ['16'], primerConcepto: 'Papelería', conceptos: 1, documentosPagados: 0, ...x,
});

describe('bitácora fiscal', () => {
  const lista = [
    f({}),
    f({ documentoId: 'b', metodoPago: 'PPD', formaPago: '99', tasas: [], tratamientos: ['exento'], proporcion: 0, baseExenta: 50, contraparteNombre: 'Farmacia' }),
    f({ documentoId: 'c', sentido: 'emitida', formaPago: '01', ivaRetenido: 10, tipo: 'E' }),
  ];

  it('filtra por PPD, forma de pago, IVA y texto sin acentos', () => {
    expect(filtrar(lista, { ...SIN_FILTROS, metodo: ['PPD'] }).map(x => x.documentoId)).toEqual(['b']);
    expect(filtrar(lista, { ...SIN_FILTROS, forma: ['01'] }).map(x => x.documentoId)).toEqual(['c']);
    expect(filtrar(lista, { ...SIN_FILTROS, iva: ['exento'] }).map(x => x.documentoId)).toEqual(['b']);
    expect(filtrar(lista, { ...SIN_FILTROS, texto: 'FARMACIA' }).length).toBe(1);
    expect(filtrar(lista, { ...SIN_FILTROS, desde: '2026-12-04' }).length).toBe(0);
  });

  it('cada opción cuenta lo que quedaría con los otros filtros', () => {
    const cols = columnasFiscales(lista, { ...SIN_FILTROS, sentido: ['recibida'] });
    const metodo = cols.find(c => c.clave === 'metodo')!;
    expect(metodo.opciones.find(o => o.clave === 'PUE')!.cuantos).toBe(1);
    expect(cols.find(c => c.clave === 'sentido')!.opciones.find(o => o.clave === 'emitida')!.cuantos).toBe(1);
  });

  it('proporción, retenciones y totales con notas de crédito en negativo', () => {
    expect(proporcionDe(f({ proporcion: 60 }))).toBe('parcial');
    expect(retencionesDe(lista[2])).toEqual(['iva_ret']);
    const t = totales(lista);
    expect(t.total).toBe(116 + 116 - 116);
    expect(t.iva['16']).toBe(16 - 16);
  });
});
