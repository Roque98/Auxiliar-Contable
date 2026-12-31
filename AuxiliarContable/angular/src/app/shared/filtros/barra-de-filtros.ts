/** Una columna de la barra de filtros: sus opciones con cuántos quedarían y lo que está marcado. */
export interface OpcionDeFiltro {
  clave: string;
  etiqueta: string;
  cuantos: number;
}

export interface ColumnaDeFiltro {
  clave: string;
  titulo: string;
  icono?: string;
  opciones: OpcionDeFiltro[];
  seleccion: string[];
}

export interface CambioDeFiltro {
  columna: string;
  seleccion: string[];
}

/** Los filtros puestos como fichas («Situación: A prueba»), en el orden de las columnas. */
export function fichasActivas(columnas: ColumnaDeFiltro[]): { columna: string; titulo: string; clave: string; etiqueta: string }[] {
  return columnas.flatMap(c => c.seleccion.map(clave => ({
    columna: c.clave, titulo: c.titulo, clave,
    etiqueta: c.opciones.find(o => o.clave === clave)?.etiqueta ?? clave,
  })));
}

/** Busca dentro de las opciones de una columna sin importar acentos ni mayúsculas. */
export function opcionesQueCoinciden(opciones: OpcionDeFiltro[], texto: string): OpcionDeFiltro[] {
  const n = (s: string) => s.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();
  const t = n(texto.trim());
  return t ? opciones.filter(o => n(o.etiqueta).includes(t)) : opciones;
}
