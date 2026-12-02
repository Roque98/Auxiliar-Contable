import { describe, expect, it } from 'vitest';
import { pestanasDe } from './pestanas';

const claves = (modo: 'estados' | 'negocio', nl: boolean | null) => pestanasDe(modo, nl).map(p => p.clave);

describe('pestañas de estados financieros y mi negocio', () => {
  it('una lucrativa ve sus cuatro estados y las notas, sin el de actividades', () => {
    expect(claves('estados', false)).toEqual(['balance', 'resultados', 'capital', 'flujos', 'notas']);
  });

  it('una no lucrativa ve situación financiera, actividades, flujos y notas (NIF B-16)', () => {
    expect(claves('estados', true)).toEqual(['balance', 'actividades', 'flujos', 'notas']);
  });

  it('mientras no se sabe, solo las que tienen las dos', () => {
    expect(claves('estados', null)).toEqual(['balance', 'flujos', 'notas']);
  });

  it('mi negocio: platícame y la operación, ningún estado financiero', () => {
    expect(claves('negocio', null)).toEqual(['platica', 'proveedores', 'clientes', 'precios', 'bancos', 'inventarios', 'rentas']);
  });
});
