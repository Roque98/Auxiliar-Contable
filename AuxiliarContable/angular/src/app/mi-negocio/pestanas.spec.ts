import { describe, expect, it } from 'vitest';
import { encabezadoDe, pestanasDe } from './pestanas';

const claves = (modo: 'estados' | 'negocio', nl: boolean | null) => pestanasDe(modo, nl).map(p => p.clave);

describe('pestañas de estados financieros y mi negocio', () => {
  it('una lucrativa ve sus cuatro estados y las notas, sin el de actividades', () => {
    expect(claves('estados', false)).toEqual(['balance', 'resultados', 'capital', 'flujos', 'notas', 'paquete']);
  });

  it('una no lucrativa ve situación financiera, actividades, flujos y notas (NIF B-16)', () => {
    expect(claves('estados', true)).toEqual(['balance', 'actividades', 'flujos', 'notas', 'paquete']);
  });

  it('mientras no se sabe, solo las que tienen las dos', () => {
    expect(claves('estados', null)).toEqual(['balance', 'flujos', 'notas', 'paquete']);
  });

  it('mi negocio: datos del contribuyente y Entes primero; riesgos, permisos, proveedores, clientes, precios, bancos, inventarios y rentas ocultos por ahora', () => {
    expect(claves('negocio', null)).toEqual(['contribuyente', 'entes', 'personal', 'contratos', 'establecimientos', 'platica']);
  });

  it('el encabezado formal: situación financiera a una fecha, los demás por el periodo', () => {
    expect(encabezadoDe('balance', 2026, 11)).toEqual({ titulo: 'Estado de situación financiera', periodo: 'Al 30 de noviembre de 2026' });
    expect(encabezadoDe('flujos', 2024, 2)?.periodo).toBe('Del 1 de enero al 29 de febrero de 2024');
    expect(encabezadoDe('capital', 2026, 11, '2026-04')?.periodo).toBe('Del 1 de abril al 30 de noviembre de 2026');
    expect(encabezadoDe('capital', 2026, 11, '2025-04')?.periodo).toBe('Del 1 de enero al 30 de noviembre de 2026');
    expect(encabezadoDe('platica', 2026, 11)).toBeNull();
  });
});
