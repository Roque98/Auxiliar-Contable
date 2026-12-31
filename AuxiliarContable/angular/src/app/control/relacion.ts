import { EstadoDePata, FormaDeTransaccion, NO_APLICA, Pata, SIN_RELACION_CON_NOMINA } from '../mi-informacion/guia';
import { GuardarPataDto, OperacionDto } from '../mi-informacion/operaciones.service';

export type Relacion =
  | 'banco_factura' | 'nomina_banco_factura' | 'solo_nomina' | 'solo_factura' | 'solo_banco' | 'efectivo_relacionado' | 'efectivo_sin_relacion';

/** Las 7 respuestas de la hoja Información a «¿con qué tiene que ver este documento?». */
export const RELACIONES: { clave: Relacion; titulo: string; ayuda: string }[] = [
  { clave: 'banco_factura', titulo: 'Con un movimiento del banco y una factura', ayuda: 'Lo pagué o me lo pagaron por banco y hay factura.' },
  { clave: 'nomina_banco_factura', titulo: 'Con nómina, banco y factura', ayuda: 'Es de un trabajador, se pagó por banco y se timbró.' },
  { clave: 'solo_nomina', titulo: 'Solo con nómina', ayuda: 'Lista de raya, incidencias, recibo de un trabajador.' },
  { clave: 'solo_factura', titulo: 'Solo con una factura', ayuda: 'Hay factura, pero no pasó por el banco.' },
  { clave: 'solo_banco', titulo: 'Solo con un movimiento del banco', ayuda: 'Pasó por el banco y no hay factura.' },
  { clave: 'efectivo_relacionado', titulo: 'Tiene que ver, pero fue en efectivo', ayuda: 'Hay o habrá factura, pero se pagó en efectivo.' },
  { clave: 'efectivo_sin_relacion', titulo: 'No tiene que ver con nada (efectivo)', ayuda: 'Gasto o venta en efectivo sin factura ni banco.' },
];

/** Lo que cada respuesta contesta en las otras patas. Lo que ya está amarrado no se toca. */
export function patasDeLaRelacion(r: Relacion, o: Pick<OperacionDto, 'factura' | 'transaccion' | 'nomina'>): Partial<Record<Pata, GuardarPataDto>> {
  const noAplica: GuardarPataDto = { estado: EstadoDePata.NoHay, motivo: NO_APLICA };
  const sinNomina: GuardarPataDto = { estado: EstadoDePata.NoHay, motivo: SIN_RELACION_CON_NOMINA };
  const efectivo: GuardarPataDto = { estado: EstadoDePata.Ligada, forma: FormaDeTransaccion.Efectivo };
  const cambios: Partial<Record<Pata, GuardarPataDto>> = {
    banco_factura: { nomina: sinNomina },
    nomina_banco_factura: {},
    solo_nomina: { factura: noAplica, transaccion: noAplica },
    solo_factura: { transaccion: noAplica, nomina: sinNomina },
    solo_banco: { factura: noAplica, nomina: sinNomina },
    efectivo_relacionado: { transaccion: efectivo, nomina: sinNomina },
    efectivo_sin_relacion: { transaccion: efectivo, factura: noAplica, nomina: sinNomina },
  }[r] as Partial<Record<Pata, GuardarPataDto>>;
  const libres = Object.entries(cambios).filter(([p]) => o[p as 'factura' | 'transaccion' | 'nomina'].estado !== EstadoDePata.Ligada);
  return Object.fromEntries(libres);
}

/** Lo que todavía falta subir o relacionar según la respuesta (para «¿ya lo subiste?»). */
export function loQueFalta(r: Relacion): Pata[] {
  return {
    banco_factura: ['transaccion', 'factura'],
    nomina_banco_factura: ['nomina', 'transaccion', 'factura'],
    solo_nomina: ['nomina'],
    solo_factura: ['factura'],
    solo_banco: ['transaccion'],
    efectivo_relacionado: ['factura'],
    efectivo_sin_relacion: [],
  }[r] as Pata[];
}

export const CLASES_DE_CONTROL: { clave: string; titulo: string; icono: string }[] = [
  { clave: 'ticket', titulo: 'Ticket', icono: 'bi-receipt' },
  { clave: 'ticket_digital', titulo: 'Ticket digital', icono: 'bi-phone' },
  { clave: 'nota_de_venta', titulo: 'Nota de venta', icono: 'bi-journal-arrow-up' },
  { clave: 'nota_de_compra', titulo: 'Nota de compra', icono: 'bi-journal-arrow-down' },
  { clave: 'reporte', titulo: 'Reporte (ventas, caja, inventario…)', icono: 'bi-clipboard-data' },
  { clave: 'contrato', titulo: 'Contrato', icono: 'bi-file-earmark-text' },
  { clave: 'vale', titulo: 'Vale', icono: 'bi-ticket-perforated' },
  { clave: 'recibo', titulo: 'Recibo o voucher', icono: 'bi-credit-card' },
  { clave: 'otro', titulo: 'Otro', icono: 'bi-three-dots' },
];

export const tituloDeClaseDeControl = (c: string | null | undefined): string => CLASES_DE_CONTROL.find(x => x.clave === c)?.titulo ?? 'Documento';
