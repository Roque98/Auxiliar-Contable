import { describe, expect, it } from 'vitest';
import { seccionDeLaHoja, seccionesDe } from './hojeador';

describe('hojear la carpeta', () => {
  it('lee dónde empieza cada sección de las palabras clave del PDF', () => {
    expect(seccionesDe('carpeta-del-mes;estados=2;ingresos=4;egresos=7;pendientes=12'))
      .toEqual({ estados: 2, ingresos: 4, egresos: 7, pendientes: 12 });
    expect(seccionesDe(null)).toEqual({});
  });

  it('sabe en qué sección va cada hoja', () => {
    const s = { estados: 2, ingresos: 4, egresos: 7, pendientes: 12 };
    expect(seccionDeLaHoja(s, 1)).toBeNull();
    expect(seccionDeLaHoja(s, 5)).toBe('ingresos');
    expect(seccionDeLaHoja(s, 7)).toBe('egresos');
    expect(seccionDeLaHoja(s, 30)).toBe('pendientes');
  });
});
