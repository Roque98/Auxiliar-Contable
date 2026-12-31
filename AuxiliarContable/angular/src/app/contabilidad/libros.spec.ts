import { describe, expect, it } from 'vitest';
import type { RenglonContableDto } from '../sistema/bitacora-fiscal.service';
import { aniosDesde, arbol, deManual, mesDisponible, polizas, porFamilia, sumas } from './libros';

const r = (tipo: string, numero: number, cuenta: string, debe: number, haber: number): RenglonContableDto => ({
  mes: 1, operacion: '', tipo, numero, fecha: '2027-01-05', concepto: 'x', uuid: null, categoria: null, rfc: null, forma: null,
  cuenta, nombre: cuenta, debe, haber, texto: '',
});

describe('contabilidad formal', () => {
  it('años desde el inicio de operaciones', () => {
    expect(aniosDesde('2024-03-15', new Date(2027, 0, 1))).toEqual([2024, 2025, 2026, 2027]);
    expect(aniosDesde(null, new Date(2027, 0, 1))).toHaveLength(6);
  });

  it('no hay meses antes del alta ni en el futuro', () => {
    const hoy = new Date(2027, 0, 10);
    expect(mesDisponible(2024, 2, '2024-03-15', hoy)).toBe(false);
    expect(mesDisponible(2024, 3, '2024-03-15', hoy)).toBe(true);
    expect(mesDisponible(2027, 2, null, hoy)).toBe(false);
  });

  it('arma pólizas con sumas iguales, ingresos primero', () => {
    const p = polizas([r('Diario', 1, '601', 100, 0), r('Diario', 1, '102', 0, 100), r('Ingresos', 4, '102', 50, 0), r('Ingresos', 4, '401', 0, 40)]);
    expect(p[0].tipo).toBe('Ingresos');
    expect(p[0].cuadra).toBe(false);
    expect(p[1].cuadra).toBe(true);
    expect(p[1].cargos).toBe(100);
  });

  it('ordena el catálogo como árbol', () => {
    const c = arbol([
      { numCta: '102-001', descripcion: 'b', codAgrup: '102.01', subCtaDe: '102', nivel: 2, naturaleza: 'D' },
      { numCta: '101', descripcion: 'a', codAgrup: '101', subCtaDe: null, nivel: 1, naturaleza: 'D' },
      { numCta: '102', descripcion: 'c', codAgrup: '102', subCtaDe: null, nivel: 1, naturaleza: 'D' },
    ]);
    expect(c.map(x => x.numCta)).toEqual(['101', '102', '102-001']);
  });

  it('suma la captura y solo cuadra con dos renglones completos', () => {
    const m = (cuenta: string, debe: number, haber: number) => ({ cuenta, nombre: '', texto: '', debe, haber });
    expect(sumas([m('601', 100, 0), m('102', 0, 100)]).cuadra).toBe(true);
    expect(sumas([m('601', 100, 0), m('102', 0, 90)]).diferencia).toBe(10);
    expect(sumas([m('601', 100, 0), m('', 0, 100)]).cuadra).toBe(false);
  });

  it('una póliza a mano se lista como las del motor', () => {
    const r = deManual({ id: 'a', tipo: 'Diario', numero: 1001, fecha: '2027-01-31', concepto: 'Depreciación', movimientos: [
      { cuenta: '613', nombre: '', texto: '', debe: 50, haber: 0 }, { cuenta: '171', nombre: '', texto: '', debe: 0, haber: 50 }] }, 1);
    expect(polizas(r)[0].cuadra).toBe(true);
    expect(r[0].categoria).toBe('manual');
  });

  it('agrupa el inventario por familia', () => {
    const p = (familia: string, valorFinal: number) => ({ familia, valorFinal, costoDeVentas: 0 }) as never;
    expect(porFamilia([p('Alimentos', 10), p('Limpieza', 50), p('Alimentos', 5)]).map(r => r.familia)).toEqual(['Limpieza', 'Alimentos']);
  });
});
