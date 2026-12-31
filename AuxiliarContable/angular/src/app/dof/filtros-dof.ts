import type { ColumnaDeFiltro } from '../shared/filtros/barra-de-filtros';
import type { NotaDelDofDto } from './dof.service';

export interface FiltrosDof { texto: string; [columna: string]: string | string[]; }
export const SIN_FILTROS_DOF: FiltrosDof = { texto: '' };

export const RELEVANCIAS: Record<string, string> = {
  '3': 'Núcleo fiscal', '2': 'Importante', '1': 'De contexto', '0': 'Sin relación',
};

export const ACCIONES: Record<string, string> = {
  reforma: 'Reforma o modifica', expide: 'Expide algo nuevo', abroga: 'Abroga o quita', reglas: 'Reglas', anexo: 'Anexo',
  indicador: 'Indicador', decreto: 'Decreto', aviso: 'Aviso',
};

const sinAcentos = (s: string) => s.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();

const COLUMNAS: { clave: string; titulo: string; icono: string; de: (n: NotaDelDofDto) => string[]; etiqueta: (k: string) => string }[] = [
  { clave: 'relevancia', titulo: 'Qué tanto importa', icono: 'bi-exclamation-diamond', de: n => [String(n.relevancia)], etiqueta: k => RELEVANCIAS[k] ?? k },
  { clave: 'materia', titulo: 'Materia', icono: 'bi-bookmark', de: n => [n.materia], etiqueta: k => k.charAt(0).toUpperCase() + k.slice(1) },
  { clave: 'accion', titulo: 'Qué hace', icono: 'bi-pencil-square', de: n => [n.accion], etiqueta: k => ACCIONES[k] ?? k },
  { clave: 'leyes', titulo: 'Ley que toca', icono: 'bi-journal-text', de: n => (n.leyes.length ? n.leyes : ['ninguna']), etiqueta: k => (k === 'ninguna' ? 'Ninguna de la biblioteca' : k) },
  { clave: 'organismo', titulo: 'Quién publica', icono: 'bi-building', de: n => [n.organismo || 'sin'], etiqueta: k => (k === 'sin' ? 'Sin organismo' : k) },
  { clave: 'edicion', titulo: 'Edición', icono: 'bi-sun', de: n => [n.edicion], etiqueta: k => k },
];

function pasa(n: NotaDelDofDto, f: FiltrosDof, sin?: string): boolean {
  const t = sinAcentos(f.texto.trim());
  if (t && !sinAcentos(`${n.titulo} ${n.organismo} ${n.leyes.join(' ')}`).includes(t)) return false;
  return COLUMNAS.every(c => {
    const sel = (f[c.clave] as string[] | undefined) ?? [];
    return c.clave === sin || !sel.length || c.de(n).some(v => sel.includes(v));
  });
}

export function filtrarDof(notas: NotaDelDofDto[], f: FiltrosDof): NotaDelDofDto[] {
  return notas.filter(n => pasa(n, f));
}

export function columnasDof(notas: NotaDelDofDto[], f: FiltrosDof): ColumnaDeFiltro[] {
  return COLUMNAS.map(c => {
    const base = notas.filter(n => pasa(n, f, c.clave));
    const cuenta = new Map<string, number>();
    for (const n of notas) for (const v of c.de(n)) if (!cuenta.has(v)) cuenta.set(v, 0);
    for (const n of base) for (const v of c.de(n)) cuenta.set(v, (cuenta.get(v) ?? 0) + 1);
    const orden = c.clave === 'relevancia' ? (a: [string, number], b: [string, number]) => b[0].localeCompare(a[0]) : (a: [string, number], b: [string, number]) => b[1] - a[1];
    return {
      clave: c.clave, titulo: c.titulo, icono: c.icono, seleccion: (f[c.clave] as string[] | undefined) ?? [],
      opciones: [...cuenta.entries()].sort(orden).map(([clave, cuantos]) => ({ clave, etiqueta: c.etiqueta(clave), cuantos })),
    };
  }).filter(c => c.opciones.length > 1 || c.seleccion.length);
}

/** Agrupa por día (lo más reciente arriba), como se lee el periódico. */
export function porDia(notas: NotaDelDofDto[]): { fecha: string; notas: NotaDelDofDto[] }[] {
  const m = new Map<string, NotaDelDofDto[]>();
  for (const n of notas) m.set(n.fecha, [...(m.get(n.fecha) ?? []), n]);
  return [...m.entries()].sort((a, b) => b[0].localeCompare(a[0]))
    .map(([fecha, ns]) => ({ fecha, notas: ns.sort((a, b) => b.relevancia - a.relevancia || a.codNota - b.codNota) }));
}
