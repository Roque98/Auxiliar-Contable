import { describe, expect, it } from 'vitest';
import { EnteDto } from './entes.service';
import { FILTROS_VACIOS, cuantosCon, filtrar } from './filtros';

function ente(p: Partial<EnteDto>): EnteDto {
  return {
    rfc: 'AAA010101AAA', nombre: 'X', origen: 'factura', tieneConstancia: false, papeles: [], comprasDelAnio: 0, ventasDelAnio: 0,
    leDebes: 0, teDebe: 0, mezcla: [], loQueSeLeCompra: [], loQueSeLeVende: [], facturas: 0, contratos: 0, ...p,
  };
}

describe('filtros de entes', () => {
  const walmart = ente({ nombre: 'Walmart', papeles: ['proveedor', 'cliente'], mezcla: [
    { tipo: 'insumo', nombre: 'M', porcentaje: 50 }, { tipo: 'gasto', nombre: 'G', porcentaje: 50 }] });
  const pemex = ente({ nombre: 'Pemex', papeles: ['proveedor'], mezcla: [{ tipo: 'gasto', nombre: 'G', porcentaje: 100 }],
    ligaDeFacturacion: 'https://x', loQueSeLeCompra: ['Gasolina magna'] });
  const juan = ente({ nombre: 'Juan Pérez', papeles: ['cliente', 'te_debe'], tieneConstancia: true });
  const todos = [walmart, pemex, juan];

  it('un ente sale en cada clasificación que le toca', () => {
    expect(filtrar(todos, { ...FILTROS_VACIOS, tipos: ['insumo'] })).toEqual([walmart]);
    expect(filtrar(todos, { ...FILTROS_VACIOS, tipos: ['gasto'] })).toEqual([walmart, pemex]);
  });

  it('dentro de un grupo basta uno y entre grupos se cumplen todos', () => {
    expect(filtrar(todos, { ...FILTROS_VACIOS, papeles: ['proveedor', 'te_debe'] })).toEqual(todos);
    expect(filtrar(todos, { ...FILTROS_VACIOS, papeles: ['cliente'], tipos: ['gasto'] })).toEqual([walmart]);
  });

  it('busca por nombre, RFC o lo que se le compra, sin acentos', () => {
    expect(filtrar(todos, { ...FILTROS_VACIOS, texto: 'perez' })).toEqual([juan]);
    expect(filtrar(todos, { ...FILTROS_VACIOS, texto: 'magna' })).toEqual([pemex]);
  });

  it('cuenta cuántos quedarían con cada opción', () => {
    expect(cuantosCon(todos, FILTROS_VACIOS, 'datos', 'con_liga')).toBe(1);
    expect(cuantosCon(todos, FILTROS_VACIOS, 'papeles', 'cliente')).toBe(2);
  });
});
