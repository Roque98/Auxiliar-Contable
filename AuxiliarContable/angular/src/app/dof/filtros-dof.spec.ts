import { describe, expect, it } from 'vitest';
import type { NotaDelDofDto } from './dof.service';
import { SIN_FILTROS_DOF, columnasDof, filtrarDof, porDia } from './filtros-dof';

const n = (codNota: number, fecha: string, relevancia: number, materia: string, leyes: string[], titulo = 'x'): NotaDelDofDto => ({
  codNota, fecha, edicion: 'Matutina', organismo: 'SHCP', titulo, materia, accion: 'reforma', relevancia, leyes, motivo: '', liga: '',
});

const datos = [
  n(1, '2026-12-29', 3, 'fiscal', ['RMF'], 'Resolución Miscelánea Fiscal para 2027'),
  n(2, '2026-12-29', 1, 'indicadores', []),
  n(3, '2026-12-30', 2, 'laboral y seguridad social', ['REPSE']),
];

describe('DOF del día', () => {
  it('filtra por relevancia, ley y texto sin acentos', () => {
    expect(filtrarDof(datos, { ...SIN_FILTROS_DOF, relevancia: ['3'] })).toHaveLength(1);
    expect(filtrarDof(datos, { ...SIN_FILTROS_DOF, leyes: ['ninguna'] })).toHaveLength(1);
    expect(filtrarDof(datos, { ...SIN_FILTROS_DOF, texto: 'miscelanea' })).toHaveLength(1);
  });

  it('las opciones cuentan con los demás filtros puestos', () => {
    const rel = columnasDof(datos, { ...SIN_FILTROS_DOF, materia: ['fiscal'] }).find(c => c.clave === 'relevancia')!;
    expect(rel.opciones.find(o => o.clave === '3')!.cuantos).toBe(1);
    expect(rel.opciones.find(o => o.clave === '1')!.cuantos).toBe(0);
  });

  it('agrupa por día, lo más reciente y lo más importante primero', () => {
    const d = porDia(datos);
    expect(d[0].fecha).toBe('2026-12-30');
    expect(d[1].notas[0].codNota).toBe(1);
  });
});
