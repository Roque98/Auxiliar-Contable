import { describe, expect, it } from 'vitest';
import { GENERAL, agrupar, filtrar } from './agrupar';
import { ExpedienteDeNominaDto } from './expediente-nomina.service';

const e: ExpedienteDeNominaDto = {
  anio: 2026, puedeEditar: true,
  trabajadores: [{ id: 'm', nombre: 'María', activo: true }],
  documentos: [
    { documentoId: '1', nombre: 'SUA.pdf', fecha: '2026-12-01', trabajadorId: null, materia: 'imss', periodo: '2026-12', origen: 'sistema' },
    { documentoId: '2', nombre: 'Incapacidad.pdf', fecha: '2026-12-02', trabajadorId: 'm', materia: 'imss', periodo: '2026-12', origen: 'usuario' },
    { documentoId: '3', nombre: 'Recibo', fecha: '2026-11-15', trabajadorId: 'm', materia: 'lisr', periodo: '2026-11', origen: 'cfdi' },
  ],
};
const vacio = { texto: '', trabajadores: [], materias: [], periodos: [] };

describe('expediente de nómina', () => {
  it('pone primero la información en general y luego a cada trabajador', () => {
    const g = agrupar(e, filtrar(e, vacio));
    expect(g.map(x => x.clave)).toEqual([GENERAL, 'm']);
    expect(g[1].porMateria).toEqual({ imss: 1, lisr: 1 });
  });

  it('filtra por trabajador, materia, periodo y texto', () => {
    expect(filtrar(e, { ...vacio, trabajadores: [GENERAL] }).map(d => d.documentoId)).toEqual(['1']);
    expect(filtrar(e, { ...vacio, materias: ['lisr'] }).map(d => d.documentoId)).toEqual(['3']);
    expect(filtrar(e, { ...vacio, periodos: ['2026-12'], texto: 'incapacidad' }).map(d => d.documentoId)).toEqual(['2']);
  });
});
