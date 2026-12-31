import { describe, expect, it } from 'vitest';
import { avanceDe, circulo, circulosDe } from './circulos';
import { EstadoDePata, FormaDeTransaccion } from './guia';

describe('círculos de la bitácora', () => {
  it('van en el orden de la hoja: banco, factura, control interno, nómina', () => {
    const p = { estado: EstadoDePata.Pendiente };
    expect(circulosDe({ factura: p, transaccion: p, controlInterno: p, nomina: p }).map(c => c.nombre))
      .toEqual(['Banco', 'Factura', 'Control interno', 'Nómina']);
  });

  it('se pintan poco a poco', () => {
    expect(circulo('transaccion', 'Banco', { estado: EstadoDePata.Ligada, forma: FormaDeTransaccion.Banco, referencia: 'R1' }).avance).toBe(75);
    expect(circulo('transaccion', 'Banco', { estado: EstadoDePata.Ligada, forma: FormaDeTransaccion.Banco, delBanco: true }).avance).toBe(100);
    expect(circulo('factura', 'Factura', { estado: EstadoDePata.Ligada, solicitudDeFacturaId: 's' }).avance).toBe(50);
    expect(circulo('factura', 'Factura', { estado: EstadoDePata.Pendiente, motivo: 'La subiré después' }).avance).toBe(35);
    expect(circulo('factura', 'Factura', { estado: EstadoDePata.Pendiente }).avance).toBe(0);
  });

  it('efectivo, no aplica y «el sistema no lo detectó» tienen su propio color', () => {
    expect(circulo('transaccion', 'Banco', { estado: EstadoDePata.Ligada, forma: FormaDeTransaccion.Efectivo }).tono).toBe('efectivo');
    expect(circulo('nomina', 'Nómina', { estado: EstadoDePata.NoHay, motivo: 'No tiene que ver con nómina' }).tono).toBe('no_aplica');
    expect(circulo('factura', 'Factura', { estado: EstadoDePata.NoHay, motivo: 'No aplica' }).tono).toBe('no_aplica');
    expect(circulo('factura', 'Factura', { estado: EstadoDePata.NoHay, motivo: 'Se perdió' }).tono).toBe('no_hay');
    expect(circulo('controlInterno', 'Control interno', { estado: EstadoDePata.Pendiente, motivo: 'El sistema no detectó que ya lo subí: revisar' }).tono).toBe('revisar');
  });

  it('el avance de la operación es el promedio de los cuatro', () => {
    const lleno = { estado: EstadoDePata.Ligada, documentoId: 'd' };
    expect(avanceDe({ factura: lleno, transaccion: lleno, controlInterno: lleno, nomina: { estado: EstadoDePata.Pendiente } })).toBe(75);
  });
});
