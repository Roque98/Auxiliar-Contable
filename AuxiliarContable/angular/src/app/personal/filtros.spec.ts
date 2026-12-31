import { describe, expect, it } from 'vitest';
import { PersonaDto } from './personal.service';
import { COLUMNAS_DE_PERSONAL, buscarEnPersona, filtrar, valoresDe } from './filtros';

function persona(p: Partial<PersonaDto>): PersonaDto {
  return { id: p.nombre ?? 'x', tipo: 'trabajador', nombre: 'X', situacion: 'indefinido', contratos: 0, ...p };
}

describe('filtros de personal', () => {
  const ana = persona({ nombre: 'Ana', area: 'Almacén', puesto: 'Ayudante general', situacion: 'a_prueba' });
  const beto = persona({ nombre: 'Beto', area: 'Almacén', puesto: 'Chofer', situacion: 'indefinido' });
  const caro = persona({ nombre: 'Caro', area: 'Ventas', puesto: 'Ayudante general', situacion: 'por_contratar', tipo: 'candidato' });
  const todos = [ana, beto, caro];
  const f = (m: Record<string, string[]>, t = '') => filtrar(todos, m, COLUMNAS_DE_PERSONAL, t, buscarEnPersona);

  it('una persona sale por su área y por su puesto', () => {
    expect(f({ area: ['almacen'] })).toEqual([ana, beto]);
    expect(f({ puesto: ['ayudante general'] })).toEqual([ana, caro]);
    expect(f({ area: ['almacen'], puesto: ['ayudante general'] })).toEqual([ana]);
  });

  it('dentro de una columna basta una opción', () => {
    expect(f({ situacion: ['a_prueba', 'por_contratar'] })).toEqual([ana, caro]);
  });

  it('los valores libres se juntan sin importar acentos ni mayúsculas', () => {
    const areas = valoresDe([...todos, persona({ area: 'almacen' })], p => p.area);
    expect(areas.map(a => a.etiqueta)).toEqual(['Almacén', 'Ventas']);
  });

  it('busca por nombre o puesto', () => {
    expect(f({}, 'chofer')).toEqual([beto]);
  });
});
