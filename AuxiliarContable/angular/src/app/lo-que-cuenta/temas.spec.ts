import { describe, expect, it } from 'vitest';
import { GrupoDeTemasDto } from './lo-que-cuenta.service';
import { filtrar, normalizar, temaDe } from './temas';

const grupos: GrupoDeTemasDto[] = [
  { estado: 'Estado de situación financiera', seccion: 'Pasivo', temas: [
    { clave: 'acreedores', nombre: 'Acreedores diversos', pregunta: '¿A quién le debes?', agregar: 'Agregar acreedor', conRfc: true, cuenta: '205' },
    { clave: 'prestamos', nombre: 'Préstamos y créditos', pregunta: '¿Tienes préstamos?', agregar: 'Agregar préstamo', conRfc: true, cuenta: '204' },
  ] },
  { estado: 'Más cuentas del catálogo', seccion: 'Activo a largo plazo', temas: [
    { clave: 'cuenta:184', nombre: '184 · Depósitos en garantía', pregunta: '', agregar: 'Agregar', conRfc: false, cuenta: '184' },
  ] },
];

describe('temas de «Mi negocio»', () => {
  it('busca sin acentos ni mayúsculas, por nombre, sección o cuenta', () => {
    expect(normalizar(' Préstamos ')).toBe('prestamos');
    expect(filtrar(grupos, 'prestamo').flatMap(g => g.temas.map(t => t.clave))).toEqual(['prestamos']);
    expect(filtrar(grupos, '184').flatMap(g => g.temas.map(t => t.clave))).toEqual(['cuenta:184']);
    expect(filtrar(grupos, 'pasivo deb').flatMap(g => g.temas.map(t => t.clave))).toEqual(['acreedores']);
    expect(filtrar(grupos, '')).toBe(grupos);
    expect(filtrar(grupos, 'zzz')).toEqual([]);
  });

  it('encuentra el tema por su clave, y «nuevo» siempre existe', () => {
    expect(temaDe(grupos, 'cuenta:184')?.nombre).toBe('184 · Depósitos en garantía');
    expect(temaDe(grupos, 'nuevo')?.nombre).toBe('Nuevo');
    expect(temaDe(grupos, 'otra')).toBeUndefined();
  });
});
