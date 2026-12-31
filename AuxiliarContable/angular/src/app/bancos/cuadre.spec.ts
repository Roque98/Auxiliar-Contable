import { describe, expect, it } from 'vitest';
import { cuadrar, describirCambio } from './cuadre';
import { MovimientoRevisadoDto } from './revision-banco.service';

const m = (naturaleza: 'abono' | 'cargo', importe: number): MovimientoRevisadoDto => ({ concepto: 'x', naturaleza, importe, editado: false });

describe('cuadre de la revisión de bancos', () => {
  it('suma entradas y salidas y compara con el saldo del banco', () => {
    const c = cuadrar([m('abono', 1000), m('cargo', 250.5)], 100, 849.5, 'debito');
    expect(c.entradas).toBe(1000);
    expect(c.salidas).toBe(250.5);
    expect(c.saldoFinalCalculado).toBe(849.5);
    expect(c.cuadra).toBe(true);
  });

  it('al corregir un importe la diferencia cambia', () => {
    expect(cuadrar([m('abono', 100)], 0, 1000, 'debito').diferencia).toBe(-900);
  });

  it('en tarjeta de crédito los cargos suben el saldo', () => {
    expect(cuadrar([m('cargo', 300), m('abono', 100)], 1000, 1200, 'credito').cuadra).toBe(true);
  });

  it('sin saldo inicial no se puede afirmar que cuadra', () => {
    expect(cuadrar([m('abono', 1)], null, 5).cuadra).toBeNull();
  });

  it('describe el cambio antes de pedir «¿está seguro?»', () => {
    const cambios = describirCambio(m('abono', 1000), { ...m('cargo', 100), concepto: 'y' });
    expect(cambios.length).toBe(3);
    expect(cambios[0]).toContain('«x» → «y»');
  });
});
