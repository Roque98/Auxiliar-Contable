// Los círculos de la bitácora (Excel «Para claudio», hoja Información, opción 5): uno por cada una de las cuatro
// clasificaciones —banco, factura, control interno y nómina—. Se pintan poco a poco: entre más completo, más lleno. Puro.
import { EstadoDePata, FormaDeTransaccion, NO_APLICA, NO_DETECTADO, Pata, SIN_RELACION_CON_NOMINA } from './guia';

export interface PataParaCirculo {
  estado: EstadoDePata;
  motivo?: string | null;
  referencia?: string | null;
  documentoId?: string | null;
  forma?: FormaDeTransaccion | null;
  delBanco?: boolean;
  solicitudDeFacturaId?: string | null;
  saldado?: string | null;
}

/**
 * completo (verde) · efectivo (pagado en efectivo, color propio) · no_aplica (no tiene que ver, gris azulado) ·
 * no_hay (contestó que no habrá, ámbar) · revisar (dice que ya lo subió y no se detectó) · pendiente.
 */
export type Tono = 'completo' | 'efectivo' | 'no_aplica' | 'no_hay' | 'revisar' | 'pendiente';

export interface Circulo {
  pata: Pata;
  nombre: string;
  /** 0 a 100: cuánto se pinta. */
  avance: number;
  tono: Tono;
  /** Para leer en voz alta y en el título («Banco: amarrado»). */
  explicacion: string;
  /** Solo el estado («amarrado», «en efectivo»…). */
  detalle: string;
}

/** En el orden de la hoja: banco, factura, control interno, nómina. */
export const PATAS_DE_LA_BITACORA: { pata: Pata; nombre: string }[] = [
  { pata: 'transaccion', nombre: 'Banco' },
  { pata: 'factura', nombre: 'Factura' },
  { pata: 'controlInterno', nombre: 'Control interno' },
  { pata: 'nomina', nombre: 'Nómina' },
];

export function circulo(pata: Pata, nombre: string, p: PataParaCirculo | undefined): Circulo {
  const c = (avance: number, tono: Tono, explicacion: string): Circulo => ({ pata, nombre, avance, tono, detalle: explicacion, explicacion: `${nombre}: ${explicacion}` });
  if (!p) {
    return c(0, 'pendiente', 'falta');
  }
  const motivo = p.motivo?.trim() ?? '';
  switch (p.estado) {
    case EstadoDePata.Ligada:
      if (pata === 'transaccion') {
        if (p.forma === FormaDeTransaccion.Efectivo) {
          return c(100, 'efectivo', 'en efectivo');
        }
        if (p.forma === FormaDeTransaccion.Credito) {
          return p.saldado ? c(100, 'completo', 'a crédito, ya pagado') : c(75, 'completo', 'a crédito, falta pagarlo');
        }
        // Con el estado de cuenta o el comprobante está completo; con solo la referencia, casi.
        return p.delBanco || p.documentoId ? c(100, 'completo', 'amarrado') : c(75, 'completo', 'con referencia, falta el comprobante o el estado de cuenta');
      }
      if (pata === 'factura' && !p.referencia && !p.documentoId && p.solicitudDeFacturaId) {
        return c(50, 'completo', 'pedida, falta que llegue');
      }
      return c(100, 'completo', 'amarrado');
    case EstadoDePata.NoHay:
      return motivo === NO_APLICA || motivo === SIN_RELACION_CON_NOMINA
        ? c(100, 'no_aplica', motivo.toLowerCase())
        : c(100, 'no_hay', motivo || 'no habrá');
    default:
      if (motivo.startsWith(NO_DETECTADO)) {
        return c(35, 'revisar', 'dice que ya lo subió; el despacho lo busca');
      }
      return motivo ? c(35, 'pendiente', motivo) : c(0, 'pendiente', 'falta');
  }
}

export interface OperacionParaCirculos {
  factura: PataParaCirculo;
  transaccion: PataParaCirculo;
  controlInterno: PataParaCirculo;
  nomina?: PataParaCirculo;
}

export function circulosDe(o: OperacionParaCirculos): Circulo[] {
  return PATAS_DE_LA_BITACORA.map(x => circulo(x.pata, x.nombre, o[x.pata as keyof OperacionParaCirculos]));
}

/** Qué tan completa está la operación (promedio de los cuatro), de 0 a 100. */
export function avanceDe(o: OperacionParaCirculos): number {
  const cs = circulosDe(o);
  return Math.round(cs.reduce((s, c) => s + c.avance, 0) / cs.length);
}

/** Los grupos de la bitácora, en el orden de la hoja (el servidor ya las manda así ordenadas). */
export function grupoDe(o: OperacionParaCirculos): { clave: number; titulo: string } {
  if (o.transaccion.estado === EstadoDePata.Ligada && (o.transaccion.forma ?? FormaDeTransaccion.Banco) === FormaDeTransaccion.Banco) {
    return { clave: 0, titulo: 'Pasaron por el banco' };
  }
  if (o.factura.estado === EstadoDePata.Ligada) {
    return { clave: 1, titulo: 'Con factura, sin banco' };
  }
  if (o.controlInterno.estado === EstadoDePata.Ligada) {
    return { clave: 2, titulo: 'Solo con control interno' };
  }
  return { clave: 3, titulo: 'Lo demás' };
}

/** Completa: los cuatro círculos llenos (amarrados, en efectivo o contestados). */
export function completa(o: OperacionParaCirculos): boolean {
  return circulosDe(o).every(c => c.avance === 100);
}
