import type { ColumnaDeFiltro } from '../shared/filtros/barra-de-filtros';
import type { FacturaFiscalDto } from './bitacora-fiscal.service';

/** Catálogo c_FormaPago del SAT. */
export const FORMAS_DE_PAGO: Record<string, string> = {
  '01': 'Efectivo', '02': 'Cheque nominativo', '03': 'Transferencia', '04': 'Tarjeta de crédito', '05': 'Monedero electrónico',
  '06': 'Dinero electrónico', '08': 'Vales de despensa', '12': 'Dación en pago', '13': 'Pago por subrogación', '14': 'Pago por consignación',
  '15': 'Condonación', '17': 'Compensación', '23': 'Novación', '24': 'Confusión', '25': 'Remisión de deuda', '26': 'Prescripción o caducidad',
  '27': 'A satisfacción del acreedor', '28': 'Tarjeta de débito', '29': 'Tarjeta de servicios', '30': 'Aplicación de anticipos',
  '31': 'Intermediario de pagos', '99': 'Por definir',
};

export const TIPOS: Record<string, string> = { I: 'Ingreso', E: 'Egreso (nota de crédito)', T: 'Traslado', N: 'Nómina', P: 'Pago' };

export const TRATAMIENTOS: Record<string, string> = {
  '16': 'IVA 16 %', '8': 'IVA 8 % (frontera)', '7': 'IVA 7 %', '0': 'Tasa 0 %', exento: 'Exento', no_objeto: 'No objeto',
};

export interface FiltrosFiscales {
  texto: string;
  desde: string;
  hasta: string;
  [columna: string]: string | string[];
}

export const SIN_FILTROS: FiltrosFiscales = { texto: '', desde: '', hasta: '' };

const sinAcentos = (s: string) => s.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();

/** Cómo cae cada factura en cada columna (puede caer en varias opciones de la misma, p. ej. IVA 16 y exento). */
const COLUMNAS: { clave: string; titulo: string; icono: string; de: (f: FacturaFiscalDto) => string[]; etiqueta: (k: string) => string }[] = [
  { clave: 'sentido', titulo: 'Emitida o recibida', icono: 'bi-arrow-left-right', de: f => [f.sentido], etiqueta: k => (k === 'emitida' ? 'Emitidas (ingresos)' : 'Recibidas (gastos)') },
  { clave: 'tipo', titulo: 'Tipo', icono: 'bi-file-earmark-text', de: f => [f.tipo], etiqueta: k => TIPOS[k] ?? k },
  { clave: 'metodo', titulo: 'PUE o PPD', icono: 'bi-hourglass-split', de: f => [f.metodoPago ?? 'sin'], etiqueta: k => ({ PUE: 'PUE (una sola exhibición)', PPD: 'PPD (parcialidades o diferido)' }[k] ?? 'Sin método') },
  { clave: 'forma', titulo: 'Forma de pago', icono: 'bi-credit-card', de: f => [f.formaPago ?? 'sin'], etiqueta: k => (FORMAS_DE_PAGO[k] ? `${k} ${FORMAS_DE_PAGO[k]}` : 'Sin forma de pago') },
  { clave: 'iva', titulo: 'IVA', icono: 'bi-percent', de: f => (f.tratamientos.length ? f.tratamientos : ['sin_iva']), etiqueta: k => TRATAMIENTOS[k] ?? (k === 'sin_iva' ? 'Sin IVA desglosado' : `IVA ${k} %`) },
  { clave: 'proporcion', titulo: 'Proporción', icono: 'bi-pie-chart', de: f => [proporcionDe(f)], etiqueta: k => ({ total: 'Todo gravado', parcial: 'Parte gravada y parte no', nada: 'Nada gravado', sin: 'Sin base' }[k] ?? k) },
  { clave: 'retenciones', titulo: 'Retenciones e IEPS', icono: 'bi-scissors', de: retencionesDe, etiqueta: k => ({ iva_ret: 'IVA retenido', isr_ret: 'ISR retenido', ieps: 'IEPS', ninguna: 'Sin retenciones ni IEPS' }[k] ?? k) },
  { clave: 'moneda', titulo: 'Moneda', icono: 'bi-currency-exchange', de: f => [f.moneda], etiqueta: k => (k === 'MXN' ? 'Moneda nacional (MXN)' : k) },
  { clave: 'uso', titulo: 'Uso del CFDI', icono: 'bi-tag', de: f => [f.usoCfdi ?? 'sin'], etiqueta: k => (k === 'sin' ? 'Sin uso' : k) },
  { clave: 'regimen', titulo: 'Régimen del emisor', icono: 'bi-building', de: f => [f.regimenEmisor ?? 'sin'], etiqueta: k => (k === '626' ? '626 RESICO' : k === 'sin' ? 'Sin régimen' : k) },
];

export function proporcionDe(f: FacturaFiscalDto): string {
  if (f.proporcion === null) return 'sin';
  return f.proporcion >= 100 ? 'total' : f.proporcion <= 0 ? 'nada' : 'parcial';
}

export function retencionesDe(f: FacturaFiscalDto): string[] {
  const r = [f.ivaRetenido > 0 ? 'iva_ret' : '', f.isrRetenido > 0 ? 'isr_ret' : '', f.ieps > 0 ? 'ieps' : ''].filter(Boolean);
  return r.length ? r : ['ninguna'];
}

function pasaTexto(f: FacturaFiscalDto, texto: string): boolean {
  const t = sinAcentos(texto.trim());
  if (!t) return true;
  return sinAcentos([f.contraparteNombre, f.contraparteRfc, f.uuid, f.serieFolio, f.primerConcepto].filter(Boolean).join(' ')).includes(t);
}

function pasa(f: FacturaFiscalDto, filtros: FiltrosFiscales, sinColumna?: string): boolean {
  if (!pasaTexto(f, filtros.texto)) return false;
  if (filtros.desde && (!f.fecha || f.fecha < filtros.desde)) return false;
  if (filtros.hasta && (!f.fecha || f.fecha > filtros.hasta)) return false;
  return COLUMNAS.every(c => {
    const sel = (filtros[c.clave] as string[] | undefined) ?? [];
    return c.clave === sinColumna || !sel.length || c.de(f).some(v => sel.includes(v));
  });
}

export function filtrar(facturas: FacturaFiscalDto[], filtros: FiltrosFiscales): FacturaFiscalDto[] {
  return facturas.filter(f => pasa(f, filtros));
}

/** Las columnas de la barra: cada opción dice cuántas quedarían con los demás filtros puestos. */
export function columnasFiscales(facturas: FacturaFiscalDto[], filtros: FiltrosFiscales): ColumnaDeFiltro[] {
  return COLUMNAS.map(c => {
    const base = facturas.filter(f => pasa(f, filtros, c.clave));
    const cuenta = new Map<string, number>();
    for (const f of facturas) for (const v of c.de(f)) if (!cuenta.has(v)) cuenta.set(v, 0);
    for (const f of base) for (const v of c.de(f)) cuenta.set(v, (cuenta.get(v) ?? 0) + 1);
    return {
      clave: c.clave, titulo: c.titulo, icono: c.icono,
      seleccion: (filtros[c.clave] as string[] | undefined) ?? [],
      opciones: [...cuenta.entries()].sort((a, b) => b[1] - a[1]).map(([clave, cuantos]) => ({ clave, etiqueta: c.etiqueta(clave), cuantos })),
    };
  }).filter(c => c.opciones.length > 1 || c.seleccion.length);
}

export interface TotalesFiscales {
  facturas: number;
  subTotal: number;
  total: number;
  iva: Record<string, number>;
  baseExenta: number;
  baseNoObjeto: number;
  ivaRetenido: number;
  isrRetenido: number;
  ieps: number;
}

/** Sumas en pesos (lo de otra moneda, al tipo de cambio de la factura). */
export function totales(facturas: FacturaFiscalDto[]): TotalesFiscales {
  const t: TotalesFiscales = { facturas: facturas.length, subTotal: 0, total: 0, iva: {}, baseExenta: 0, baseNoObjeto: 0, ivaRetenido: 0, isrRetenido: 0, ieps: 0 };
  for (const f of facturas) {
    const tc = f.moneda === 'MXN' ? 1 : f.tipoDeCambio || 1;
    const signo = f.tipo === 'E' ? -1 : 1;
    t.subTotal += signo * f.subTotal * tc;
    t.total += signo * f.total * tc;
    for (const x of f.tasas) t.iva[x.tasa] = (t.iva[x.tasa] ?? 0) + signo * x.iva * tc;
    t.baseExenta += signo * f.baseExenta * tc;
    t.baseNoObjeto += signo * f.baseNoObjeto * tc;
    t.ivaRetenido += signo * f.ivaRetenido * tc;
    t.isrRetenido += signo * f.isrRetenido * tc;
    t.ieps += signo * f.ieps * tc;
  }
  return t;
}
