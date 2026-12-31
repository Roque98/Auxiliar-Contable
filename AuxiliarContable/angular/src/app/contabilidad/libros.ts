import type { RenglonContableDto } from '../sistema/bitacora-fiscal.service';
import type { CuentaDelCatalogoDto } from './libros.service';

export const MESES_CORTOS = ['Ene', 'Feb', 'Mar', 'Abr', 'May', 'Jun', 'Jul', 'Ago', 'Sep', 'Oct', 'Nov', 'Dic'];

/** Los años de las pestañas: del inicio de operaciones (o 5 atrás si no se sabe) al año actual. */
export function aniosDesde(inicio: string | null, hoy: Date): number[] {
  const actual = hoy.getFullYear();
  const desde = inicio && /^\d{4}-/.test(inicio) ? Math.max(Number(inicio.slice(0, 4)), actual - 15) : actual - 5;
  const r: number[] = [];
  for (let a = Math.min(desde, actual); a <= actual; a++) r.push(a);
  return r;
}

/** ¿El mes existe para la empresa? (no antes de su alta ni después de hoy). */
export function mesDisponible(anio: number, mes: number, inicio: string | null, hoy: Date): boolean {
  const clave = anio * 100 + mes;
  if (clave > hoy.getFullYear() * 100 + hoy.getMonth() + 1) return false;
  if (inicio && /^\d{4}-\d{2}/.test(inicio)) return clave >= Number(inicio.slice(0, 4)) * 100 + Number(inicio.slice(5, 7));
  return true;
}

export interface PolizaFormal {
  clave: string;
  tipo: string;
  numero: number;
  fecha: string;
  concepto: string;
  uuid: string | null;
  movimientos: RenglonContableDto[];
  cargos: number;
  abonos: number;
  cuadra: boolean;
}

const ORDEN_TIPO: Record<string, number> = { Ingresos: 1, Egresos: 2, Diario: 3 };

/** Junta los renglones en pólizas como en un sistema contable: encabezado, movimientos y sumas iguales. */
export function polizas(renglones: RenglonContableDto[]): PolizaFormal[] {
  const m = new Map<string, PolizaFormal>();
  for (const r of renglones) {
    const clave = `${r.mes}-${r.tipo}-${r.numero}`;
    const p = m.get(clave) ?? { clave, tipo: r.tipo, numero: r.numero, fecha: r.fecha.slice(0, 10), concepto: r.concepto, uuid: r.uuid, movimientos: [], cargos: 0, abonos: 0, cuadra: true };
    p.movimientos.push(r);
    p.cargos += r.debe;
    p.abonos += r.haber;
    m.set(clave, p);
  }
  return [...m.values()]
    .map(p => ({ ...p, cuadra: Math.abs(p.cargos - p.abonos) < 0.01 }))
    .sort((a, b) => (ORDEN_TIPO[a.tipo] ?? 9) - (ORDEN_TIPO[b.tipo] ?? 9) || a.numero - b.numero);
}

/** El catálogo en orden de árbol: cada subcuenta debajo de su cuenta, con su nivel para la sangría. */
export function arbol(cuentas: CuentaDelCatalogoDto[]): CuentaDelCatalogoDto[] {
  const hijos = new Map<string, CuentaDelCatalogoDto[]>();
  const todas = new Set(cuentas.map(c => c.numCta));
  const raices: CuentaDelCatalogoDto[] = [];
  for (const c of cuentas) {
    if (c.subCtaDe && todas.has(c.subCtaDe)) hijos.set(c.subCtaDe, [...(hijos.get(c.subCtaDe) ?? []), c]);
    else raices.push(c);
  }
  const r: CuentaDelCatalogoDto[] = [];
  const orden = (a: CuentaDelCatalogoDto, b: CuentaDelCatalogoDto) => a.numCta.localeCompare(b.numCta, 'es', { numeric: true });
  const visitar = (c: CuentaDelCatalogoDto, profundidad: number) => {
    if (profundidad > 20) return;
    r.push(c);
    for (const h of (hijos.get(c.numCta) ?? []).sort(orden)) visitar(h, profundidad + 1);
  };
  for (const c of raices.sort(orden)) visitar(c, 0);
  return r;
}
