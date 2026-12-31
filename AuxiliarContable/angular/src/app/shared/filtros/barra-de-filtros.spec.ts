import { describe, expect, it } from 'vitest';
import { fichasActivas, opcionesQueCoinciden } from './barra-de-filtros';

describe('barra de filtros', () => {
  const columnas = [
    { clave: 'situacion', titulo: 'Situación', opciones: [{ clave: 'a_prueba', etiqueta: 'A prueba', cuantos: 2 }], seleccion: ['a_prueba'] },
    { clave: 'area', titulo: 'Área', opciones: [{ clave: 'almacen', etiqueta: 'Almacén', cuantos: 3 }], seleccion: [] },
  ];

  it('las fichas dicen columna y opción', () => {
    expect(fichasActivas(columnas)).toEqual([{ columna: 'situacion', titulo: 'Situación', clave: 'a_prueba', etiqueta: 'A prueba' }]);
  });

  it('el buscador del menú no distingue acentos', () => {
    expect(opcionesQueCoinciden(columnas[1].opciones, 'ALMACEN').length).toBe(1);
    expect(opcionesQueCoinciden(columnas[1].opciones, 'ventas').length).toBe(0);
  });
});
