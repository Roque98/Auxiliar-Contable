/** Las secciones que el PDF trae en sus palabras clave: «carpeta-del-mes;estados=2;ingresos=4;…» → { estados: 2, … }. */
export function seccionesDe(palabras: string | null | undefined): Record<string, number> {
  const r: Record<string, number> = {};
  for (const parte of (palabras ?? '').split(';')) {
    const m = /^([a-z]+)=(\d+)$/.exec(parte.trim());
    if (m) {
      r[m[1]] = Number(m[2]);
    }
  }
  return r;
}

/** En qué sección cae una hoja (la última que empieza en o antes de ella); null en la portada. */
export function seccionDeLaHoja(secciones: Record<string, number>, hoja: number): string | null {
  let mejor: string | null = null;
  let inicio = 0;
  for (const [clave, desde] of Object.entries(secciones)) {
    if (desde <= hoja && desde >= inicio) {
      mejor = clave;
      inicio = desde;
    }
  }
  return mejor;
}
