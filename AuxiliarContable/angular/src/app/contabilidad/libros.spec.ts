import { describe, expect, it } from 'vitest';
import type { RenglonContableDto } from '../sistema/bitacora-fiscal.service';
import { aniosDesde, arbol, mesDisponible, polizas } from './libros';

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
});
