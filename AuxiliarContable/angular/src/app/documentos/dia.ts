/** El día de una fecha «AAAA-MM-DD…» (null si no se puede leer). */
export function diaDe(fecha: string | null | undefined): number | null {
  const d = Number((fecha ?? '').substring(8, 10));
  return Number.isInteger(d) && d >= 1 && d <= 31 ? d : null;
}
