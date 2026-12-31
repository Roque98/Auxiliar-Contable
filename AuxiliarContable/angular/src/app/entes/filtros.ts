import { EnteDto } from './entes.service';

/**
 * Filtros como los de Excel: dentro de un mismo grupo basta con cumplir uno (proveedor O cliente); entre grupos hay que
 * cumplirlos todos (proveedor Y lo que se le compra es gasto). Un ente sale en todas las clasificaciones que le tocan:
 * «le compras mercancía y gasto» aparece filtrando por mercancía y filtrando por gasto (Excel «Para claudio»).
 */
export interface Filtros {
  texto: string;
  papeles: string[];
  tipos: string[];
  datos: string[];
}

export const FILTROS_VACIOS: Filtros = { texto: '', papeles: [], tipos: [], datos: [] };

export const PAPELES: { clave: string; etiqueta: string }[] = [
  { clave: 'proveedor', etiqueta: 'Le compras' },
  { clave: 'cliente', etiqueta: 'Le vendes' },
  { clave: 'le_debes', etiqueta: 'Le debes' },
  { clave: 'te_debe', etiqueta: 'Te debe' },
  { clave: 'personal', etiqueta: 'Es tu personal' },
];

export const TIPOS: { clave: string; etiqueta: string }[] = [
  { clave: 'insumo', etiqueta: 'Mercancía o insumo' },
  { clave: 'gasto', etiqueta: 'Gasto' },
  { clave: 'activo_fijo', etiqueta: 'Activo fijo' },
  { clave: 'financiero', etiqueta: 'Financiero' },
  { clave: 'anticipo', etiqueta: 'Anticipo' },
  { clave: 'otro', etiqueta: 'Otro' },
];

export const DATOS: { clave: string; etiqueta: string }[] = [
  { clave: 'con_constancia', etiqueta: 'Con constancia' },
  { clave: 'sin_constancia', etiqueta: 'Sin constancia' },
  { clave: 'con_liga', etiqueta: 'Con página para facturar' },
  { clave: 'lista_69b', etiqueta: 'En la lista 69-B' },
];

function sinAcentos(s: string): string {
  return s.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase();
}

function cumpleDato(e: EnteDto, dato: string): boolean {
  switch (dato) {
    case 'con_constancia': return e.tieneConstancia;
    case 'sin_constancia': return !e.tieneConstancia;
    case 'con_liga': return !!e.ligaDeFacturacion;
    case 'lista_69b': return !!e.situacion69B;
    default: return true;
  }
}

export function filtrar(entes: EnteDto[], f: Filtros): EnteDto[] {
  const buscado = sinAcentos(f.texto.trim());
  return entes.filter(e =>
    (f.papeles.length === 0 || f.papeles.some(p => e.papeles.includes(p)))
    && (f.tipos.length === 0 || f.tipos.some(t => e.mezcla.some(m => m.tipo === t)))
    && (f.datos.length === 0 || f.datos.some(d => cumpleDato(e, d)))
    && (buscado.length === 0 || sinAcentos([e.nombre, e.rfc, e.nombreComercial ?? '', ...e.loQueSeLeCompra, ...e.loQueSeLeVende].join(' ')).includes(buscado)));
}

/** Cuántos entes quedarían con cada opción marcada (además de los demás filtros): el número junto a cada casilla. */
export function cuantosCon(entes: EnteDto[], f: Filtros, grupo: 'papeles' | 'tipos' | 'datos', clave: string): number {
  return filtrar(entes, { ...f, [grupo]: [clave] }).length;
}
