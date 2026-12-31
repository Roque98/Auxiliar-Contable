import { ContratoDto, PersonaDto } from './personal.service';

/**
 * Filtros como los de Excel para Personal y Contratos: dentro de una columna basta con cumplir una opción; entre
 * columnas se cumplen todas. Una persona sale en cada clasificación que le toca (por área y por puesto a la vez).
 */
export type Marcados = Record<string, string[]>;

export interface Opcion {
  clave: string;
  etiqueta: string;
}

export const SITUACIONES: Opcion[] = [
  { clave: 'por_contratar', etiqueta: 'Por contratar' },
  { clave: 'a_prueba', etiqueta: 'A prueba' },
  { clave: 'capacitacion', etiqueta: 'Capacitación inicial' },
  { clave: 'determinado', etiqueta: 'Tiempo u obra determinada' },
  { clave: 'indefinido', etiqueta: 'Indefinido' },
  { clave: 'sin_dato', etiqueta: 'Sin tipo de contrato' },
  { clave: 'baja', etiqueta: 'Baja' },
];

export const TIPOS_DE_CONTRATO_LABORAL: Opcion[] = [
  { clave: 'indefinido', etiqueta: 'Por tiempo indefinido' },
  { clave: 'prueba', etiqueta: 'Periodo a prueba' },
  { clave: 'capacitacion_inicial', etiqueta: 'Capacitación inicial' },
  { clave: 'tiempo_determinado', etiqueta: 'Por tiempo determinado' },
  { clave: 'obra_determinada', etiqueta: 'Por obra determinada' },
  { clave: 'temporada', etiqueta: 'Por temporada' },
];

export const CONTRAPARTES: Opcion[] = [
  { clave: 'proveedor', etiqueta: 'Proveedor' },
  { clave: 'cliente', etiqueta: 'Cliente' },
  { clave: 'acreedor', etiqueta: 'Acreedor' },
  { clave: 'banco', etiqueta: 'Banco' },
  { clave: 'personal', etiqueta: 'Personal' },
  { clave: 'socio', etiqueta: 'Socio' },
  { clave: 'interna', etiqueta: 'Interna (política de la empresa)' },
  { clave: 'otro', etiqueta: 'Otro' },
];

export const CLASES: Opcion[] = [
  { clave: 'compraventa', etiqueta: 'Compraventa' },
  { clave: 'prestacion_de_servicios', etiqueta: 'Prestación de servicios' },
  { clave: 'arrendamiento', etiqueta: 'Arrendamiento' },
  { clave: 'credito_o_prestamo', etiqueta: 'Crédito o préstamo' },
  { clave: 'laboral', etiqueta: 'Laboral' },
  { clave: 'comision_o_mediacion', etiqueta: 'Comisión o mediación' },
  { clave: 'suministro', etiqueta: 'Suministro' },
  { clave: 'franquicia', etiqueta: 'Franquicia' },
  { clave: 'confidencialidad', etiqueta: 'Confidencialidad' },
  { clave: 'sociedad_o_asociacion', etiqueta: 'Sociedad o asociación' },
  { clave: 'comodato', etiqueta: 'Comodato' },
  { clave: 'reglamento_interior', etiqueta: 'Reglamento interior de trabajo' },
  { clave: 'politica_interna', etiqueta: 'Política interna' },
  { clave: 'otro', etiqueta: 'Otro' },
];

export const VIGENCIAS: Opcion[] = [
  { clave: 'vigente', etiqueta: 'Vigente' },
  { clave: 'por_vencer', etiqueta: 'Vence pronto' },
  { clave: 'vencido', etiqueta: 'Vencido' },
  { clave: 'sin_fecha', etiqueta: 'Sin fecha de fin' },
];

export function etiqueta(opciones: Opcion[], clave: string | null | undefined): string {
  return opciones.find(o => o.clave === clave)?.etiqueta ?? (clave || '—');
}

export function sinAcentos(s: string): string {
  return s.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase();
}

/** Los valores distintos de una columna libre (áreas, puestos), ordenados, para hacerlos casillas. */
export function valoresDe<T>(filas: T[], campo: (f: T) => string | null | undefined): Opcion[] {
  const vistos = new Map<string, string>();
  for (const f of filas) {
    const v = campo(f)?.trim();
    if (v && !vistos.has(sinAcentos(v))) {
      vistos.set(sinAcentos(v), v);
    }
  }
  return [...vistos.entries()].sort((a, b) => a[1].localeCompare(b[1], 'es')).map(([clave, etiqueta]) => ({ clave, etiqueta }));
}

/** Filtra con varias columnas a la vez. `columnas` dice cómo leer cada columna de una fila. */
export function filtrar<T>(filas: T[], marcados: Marcados, columnas: Record<string, (f: T) => string | null | undefined>,
  texto: string, buscarEn: (f: T) => string): T[] {
  const buscado = sinAcentos(texto.trim());
  return filas.filter(f =>
    Object.entries(marcados).every(([col, claves]) => {
      if (claves.length === 0 || !columnas[col]) {
        return true;
      }
      const valor = columnas[col](f);
      return claves.includes(valor ? sinAcentos(valor) : '') || claves.includes(valor ?? '');
    })
    && (buscado.length === 0 || sinAcentos(buscarEn(f)).includes(buscado)));
}

export const COLUMNAS_DE_PERSONAL: Record<string, (p: PersonaDto) => string | null | undefined> = {
  situacion: p => p.situacion,
  area: p => p.area,
  puesto: p => p.puesto,
};

export const buscarEnPersona = (p: PersonaDto) =>
  [p.nombre, p.curp, p.rfc, p.nss, p.puesto, p.area, p.domicilio, p.telefono].filter(Boolean).join(' ');

export const COLUMNAS_DE_CONTRATOS: Record<string, (c: ContratoDto) => string | null | undefined> = {
  contraparte: c => c.contraparte,
  clase: c => c.clase,
  vigencia: c => c.vigencia,
  rfc: c => c.rfc,
};

export const buscarEnContrato = (c: ContratoDto) =>
  [c.titulo, c.nombreDeLaContraparte, c.rfc, c.nombreDelTrabajador, c.notas, c.nombreDelDocumento].filter(Boolean).join(' ');
