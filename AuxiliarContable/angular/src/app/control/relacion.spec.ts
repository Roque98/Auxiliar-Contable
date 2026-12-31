import { describe, expect, it } from 'vitest';
import { EstadoDePata, FormaDeTransaccion, NO_APLICA, SIN_RELACION_CON_NOMINA } from '../mi-informacion/guia';
import { loQueFalta, patasDeLaRelacion } from './relacion';

const pata = (estado: EstadoDePata) => ({ estado } as never);
const op = { factura: pata(EstadoDePata.Pendiente), transaccion: pata(EstadoDePata.Pendiente), nomina: pata(EstadoDePata.Pendiente) };

describe('las 7 relaciones de control interno', () => {
  it('efectivo sin relación: efectivo, sin factura y sin nómina', () => {
    const p = patasDeLaRelacion('efectivo_sin_relacion', op);
    expect(p.transaccion).toEqual({ estado: EstadoDePata.Ligada, forma: FormaDeTransaccion.Efectivo });
    expect(p.factura?.motivo).toBe(NO_APLICA);
    expect(p.nomina?.motivo).toBe(SIN_RELACION_CON_NOMINA);
    expect(loQueFalta('efectivo_sin_relacion')).toEqual([]);
  });

  it('solo nómina: factura y banco no aplican; falta la nómina', () => {
    const p = patasDeLaRelacion('solo_nomina', op);
    expect(p.factura?.estado).toBe(EstadoDePata.NoHay);
    expect(p.transaccion?.estado).toBe(EstadoDePata.NoHay);
    expect(p.nomina).toBeUndefined();
    expect(loQueFalta('solo_nomina')).toEqual(['nomina']);
  });

  it('no toca lo que ya está amarrado', () => {
    const p = patasDeLaRelacion('solo_banco', { ...op, factura: pata(EstadoDePata.Ligada) });
    expect(p.factura).toBeUndefined();
    expect(p.nomina?.estado).toBe(EstadoDePata.NoHay);
  });
});
