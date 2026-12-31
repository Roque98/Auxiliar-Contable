import { MovimientoRevisadoDto, TipoDeCuenta } from './revision-banco.service';

export interface Cuadre {
  entradas: number;
  salidas: number;
  /** Saldo inicial más (o menos, en crédito) lo de la tabla. Null si no hay saldo inicial. */
  saldoFinalCalculado: number | null;
  /** Calculado menos el que dice el banco. Null si falta alguno. */
  diferencia: number | null;
  cuadra: boolean | null;
}

const redondear = (n: number): number => Math.round(n * 100) / 100;

/**
 * Las sumas de la tabla: si el cliente corrige un importe, cambian solas. En una tarjeta de crédito el saldo es lo que se
 * debe: los cargos lo suben y los abonos (pagos) lo bajan.
 */
export function cuadrar(movimientos: MovimientoRevisadoDto[], saldoInicial: number | null | undefined,
  saldoFinal: number | null | undefined, tipo?: TipoDeCuenta | null): Cuadre {
  const entradas = redondear(movimientos.filter(m => m.naturaleza === 'abono').reduce((s, m) => s + (m.importe || 0), 0));
  const salidas = redondear(movimientos.filter(m => m.naturaleza === 'cargo').reduce((s, m) => s + (m.importe || 0), 0));
  const saldoFinalCalculado = saldoInicial == null ? null
    : redondear(tipo === 'credito' ? saldoInicial + salidas - entradas : saldoInicial + entradas - salidas);
  const diferencia = saldoFinalCalculado == null || saldoFinal == null ? null : redondear(saldoFinalCalculado - saldoFinal);
  return { entradas, salidas, saldoFinalCalculado, diferencia, cuadra: diferencia == null ? null : Math.abs(diferencia) < 0.01 };
}

/** Lo que se le enseña al cliente antes de cambiar: «Importe: $1,000.00 → $100.00». */
export function describirCambio(antes: MovimientoRevisadoDto, despues: MovimientoRevisadoDto): string[] {
  const dinero = (n: number) => n.toLocaleString('es-MX', { style: 'currency', currency: 'MXN' });
  const cambios: string[] = [];
  if ((antes.fecha ?? '') !== (despues.fecha ?? '')) cambios.push(`Fecha: ${antes.fecha || '—'} → ${despues.fecha || '—'}`);
  if (antes.concepto !== despues.concepto) cambios.push(`Concepto: «${antes.concepto}» → «${despues.concepto}»`);
  if (antes.naturaleza !== despues.naturaleza) cambios.push(`Era ${antes.naturaleza === 'abono' ? 'entrada' : 'salida'} y ahora es ${despues.naturaleza === 'abono' ? 'entrada' : 'salida'}`);
  if (antes.importe !== despues.importe) cambios.push(`Importe: ${dinero(antes.importe)} → ${dinero(despues.importe)}`);
  return cambios;
}
