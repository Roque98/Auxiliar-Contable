import { describe, expect, it } from 'vitest';
import type { RenglonContableDto } from './bitacora-fiscal.service';
import { columnasContables, filtrarContable, mayorDe, porCuenta, sumaContable } from './filtros-contables';
import { SIN_FILTROS } from './filtros-fiscales';

const r = (cuenta: string, nombre: string, debe: number, haber: number, extra: Partial<RenglonContableDto> = {}): RenglonContableDto => ({
  mes: 5, operacion: '', tipo: 'Egresos', numero: 1, fecha: '2026-05-10', concepto: 'Renta', uuid: 'ABC', categoria: null, rfc: null, forma: null,
  cuenta, nombre, debe, haber, texto: '', ...extra,
});

const datos = [
  r('601-01', 'Renta', 1000, 0),
  r('118-01', 'IVA acreditable', 160, 0),
  r('102-01', 'Bancos', 0, 1160),
  r('401-01', 'Ventas', 0, 500, { tipo: 'Ingresos', numero: 2, uuid: null }),
  r('102-01', 'Bancos', 500, 0, { tipo: 'Ingresos', numero: 2, uuid: null }),
];

describe('luz contable', () => {
  it('saca la cuenta de mayor', () => {
    expect(mayorDe('102-01')).toBe('102');
    expect(mayorDe('102.01.003')).toBe('102');
  });

  it('filtra por grupo, mayor y soporte', () => {
    expect(filtrarContable(datos, { ...SIN_FILTROS, grupo: ['1'] })).toHaveLength(3);
    expect(filtrarContable(datos, { ...SIN_FILTROS, mayor: ['102'] })).toHaveLength(2);
    expect(filtrarContable(datos, { ...SIN_FILTROS, soporte: ['sin'] })).toHaveLength(2);
    expect(filtrarContable(datos, { ...SIN_FILTROS, texto: 'iva' })).toHaveLength(1);
  });

  it('cuenta las opciones con los demás filtros puestos', () => {
    const cols = columnasContables(datos, { ...SIN_FILTROS, tipo: ['Ingresos'] });
    const grupo = cols.find(c => c.clave === 'grupo')!;
    expect(grupo.opciones.find(o => o.clave === '1')!.cuantos).toBe(1);
    expect(grupo.opciones.find(o => o.clave === '6')!.cuantos).toBe(0);
  });

  it('resume por cuenta y cuadra debe con haber', () => {
    const bancos = porCuenta(datos).find(c => c.cuenta === '102-01')!;
    expect(bancos.saldo).toBe(-660);
    const s = sumaContable(datos);
    expect(s.polizas).toBe(2);
    expect(s.debe).toBe(s.haber);
  });
});
