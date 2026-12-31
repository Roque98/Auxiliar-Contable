import type { RenglonContableDto } from '../sistema/bitacora-fiscal.service';
import type { CuentaDelCatalogoDto, MovimientoManualDto, PolizaManualDto, ProductoDeInventarioDto } from './libros.service';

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

/** Una póliza capturada a mano, con la misma forma que las del motor (para listarlas juntas). */
export function deManual(p: PolizaManualDto, mes: number): RenglonContableDto[] {
  return p.movimientos.map(m => ({
    mes, operacion: 'manual:' + p.id, tipo: p.tipo, numero: p.numero, fecha: p.fecha, concepto: p.concepto, uuid: null,
    categoria: 'manual', rfc: null, forma: null, cuenta: m.cuenta, nombre: m.nombre, debe: m.debe, haber: m.haber, texto: m.texto,
  }));
}

/** Cargos, abonos y diferencia de los renglones que se están capturando. */
export function sumas(movs: MovimientoManualDto[]): { cargos: number; abonos: number; diferencia: number; cuadra: boolean } {
  const r2 = (n: number) => Math.round(n * 100) / 100;
  const cargos = r2(movs.reduce((s, m) => s + (Number(m.debe) || 0), 0));
  const abonos = r2(movs.reduce((s, m) => s + (Number(m.haber) || 0), 0));
  const capturados = movs.filter(m => m.cuenta.trim() && ((Number(m.debe) || 0) > 0) !== ((Number(m.haber) || 0) > 0)).length;
  return { cargos, abonos, diferencia: r2(cargos - abonos), cuadra: cargos > 0 && cargos === abonos && capturados >= 2 };
}

export interface ResumenDeInventario {
  familia: string;
  productos: number;
  valorFinal: number;
  costoDeVentas: number;
}

/** Totales por familia (segmento del catálogo del SAT), solo mercancía y lo que solo se vende. */
export function porFamilia(productos: ProductoDeInventarioDto[]): ResumenDeInventario[] {
  const m = new Map<string, ResumenDeInventario>();
  for (const p of productos) {
    const r = m.get(p.familia) ?? { familia: p.familia, productos: 0, valorFinal: 0, costoDeVentas: 0 };
    r.productos++;
    r.valorFinal += p.valorFinal;
    r.costoDeVentas += p.costoDeVentas;
    m.set(p.familia, r);
  }
  return [...m.values()].sort((a, b) => b.valorFinal - a.valorFinal);
}
