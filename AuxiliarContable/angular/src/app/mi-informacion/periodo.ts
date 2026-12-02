import { TipoDeDocumento } from '../documentos/tipos';

/** Hasta cuántos archivos por casilla en cada subida (mientras se decide el almacenamiento). */
export const MAX_POR_TIPO = 100;

export type Periodo = 'semana' | 'quincena' | 'mes';
export type ZonaDelPeriodo = 'facturas' | 'banco' | 'control';

export interface ZonaDeSubida {
  clave: ZonaDelPeriodo;
  titulo: string;
  icono: string;
  ayuda: string;
  acepta: string;
}

export const ZONAS_DEL_PERIODO: ZonaDeSubida[] = [
  {
    clave: 'facturas', titulo: 'Facturas', icono: 'bi-receipt',
    ayuda: 'Los XML emitidos y recibidos (y sus PDF, si los tienes), o un .zip con los XML. Cada factura se acomoda en el mes de su fecha.',
    acepta: '.xml,.pdf,.zip,application/xml,text/xml,application/pdf,application/zip',
  },
  {
    clave: 'banco', titulo: 'Banco', icono: 'bi-bank',
    ayuda: 'Estados de cuenta en PDF y capturas de transferencias o pagos (fotos o imágenes).',
    acepta: '.pdf,.jpg,.jpeg,.png,application/pdf,image/*',
  },
  {
    clave: 'control', titulo: 'Control interno', icono: 'bi-clipboard-check',
    ayuda: 'Tickets, notas, fotos de lo que compraste, contratos y cotizaciones.',
    acepta: '.pdf,.jpg,.jpeg,.png,.heic,application/pdf,image/*',
  },
];

const ES_XML = (a: { name: string; type: string }) => /\.xml$/i.test(a.name) || a.type.includes('xml');
const ES_IMAGEN = (a: { name: string; type: string }) => a.type.startsWith('image/') || /\.(jpe?g|png|heic)$/i.test(a.name);

/** A qué tipo de la bóveda va un archivo según su casilla, y si se fecha con el mes del periodo (lo que no trae fecha). */
export function destinoDe(zona: ZonaDelPeriodo, a: { name: string; type: string }): [TipoDeDocumento, boolean] {
  switch (zona) {
    case 'facturas':
      return ES_XML(a) ? [TipoDeDocumento.Cfdi, false] : [TipoDeDocumento.Otro, true];
    case 'banco':
      return ES_IMAGEN(a) ? [TipoDeDocumento.ComprobanteDePago, true] : [TipoDeDocumento.EstadoDeCuenta, true];
    default:
      return [TipoDeDocumento.ControlInterno, true];
  }
}

/** El mes al que va lo que no trae fecha: el del día con que empieza el periodo. */
export function mesDelPeriodo(fecha: string): { anio: number; mes: number } {
  const [a, m] = fecha.split('-').map(Number);
  return { anio: a || new Date().getFullYear(), mes: m || new Date().getMonth() + 1 };
}

const MESES = ['enero', 'febrero', 'marzo', 'abril', 'mayo', 'junio', 'julio', 'agosto', 'septiembre', 'octubre', 'noviembre', 'diciembre'];

/** «La semana del 2 de diciembre de 2026», «la primera quincena de diciembre de 2026», «diciembre de 2026». */
export function textoDelPeriodo(periodo: Periodo, fecha: string): string {
  const [a, m, d] = fecha.split('-').map(Number);
  if (!a || !m || !d) {
    return '';
  }
  const mes = `${MESES[m - 1]} de ${a}`;
  switch (periodo) {
    case 'semana':
      return `la semana del ${d} de ${mes}`;
    case 'quincena':
      return `la ${d <= 15 ? 'primera' : 'segunda'} quincena de ${mes}`;
    default:
      return mes;
  }
}
