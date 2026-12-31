import { DocumentoDeNominaDto, ExpedienteDeNominaDto } from './expediente-nomina.service';

export interface FiltrosDeNomina { texto: string; trabajadores: string[]; materias: string[]; periodos: string[] }

export const GENERAL = 'general';

const sinAcentos = (s: string) => s.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();

/** Lo que pasa los filtros (trabajador «general» = Información en general). */
export function filtrar(e: ExpedienteDeNominaDto, f: FiltrosDeNomina): DocumentoDeNominaDto[] {
  const t = sinAcentos(f.texto.trim());
  return e.documentos.filter(d =>
    (!f.trabajadores.length || f.trabajadores.includes(d.trabajadorId ?? GENERAL))
    && (!f.materias.length || f.materias.includes(d.materia))
    && (!f.periodos.length || f.periodos.includes(d.periodo ?? ''))
    && (!t || sinAcentos(`${d.nombre} ${d.detalle ?? ''} ${d.fundamento ?? ''}`).includes(t)));
}

/** Primero «Información en general» (la matriz) y luego cada trabajador con lo suyo y cuántos hay por materia. */
export function agrupar(e: ExpedienteDeNominaDto, docs: DocumentoDeNominaDto[]): { clave: string; nombre: string; detalle: string; docs: DocumentoDeNominaDto[]; porMateria: Record<string, number> }[] {
  const grupo = (clave: string, nombre: string, detalle: string, lista: DocumentoDeNominaDto[]) => ({
    clave, nombre, detalle, docs: lista,
    porMateria: lista.reduce<Record<string, number>>((m, d) => ({ ...m, [d.materia]: (m[d.materia] ?? 0) + 1 }), {}),
  });
  return [
    grupo(GENERAL, 'Información en general', 'Lo que afecta a todos: listas de raya, SUA, pagos del IMSS…', docs.filter(d => !d.trabajadorId)),
    ...e.trabajadores.map(t => grupo(t.id, t.nombre, [t.puesto, t.rfc, t.activo ? null : 'baja'].filter(Boolean).join(' · '),
      docs.filter(d => d.trabajadorId === t.id))),
  ];
}
