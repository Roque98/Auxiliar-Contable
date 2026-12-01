import { TipoDeDocumento } from '../documentos/tipos';

/**
 * Lo que el chat sabe subir. La constancia va al perfil (se lee y llena datos); un .zip, a la bóveda como facturas (sus
 * XML); lo demás, a la bóveda con su tipo.
 */
export type TipoParaAdjuntar = TipoDeDocumento | 'csf' | 'zip';

export const TIPOS_PARA_ADJUNTAR: { valor: TipoParaAdjuntar; nombre: string }[] = [
  { valor: TipoDeDocumento.Cfdi, nombre: 'Factura (XML)' },
  { valor: TipoDeDocumento.EstadoDeCuenta, nombre: 'Estado de cuenta' },
  { valor: 'csf', nombre: 'Constancia fiscal' },
  { valor: 'zip', nombre: 'Facturas en .zip' },
  { valor: TipoDeDocumento.ComprobanteDePago, nombre: 'Comprobante de pago (transferencia)' },
  { valor: TipoDeDocumento.ControlInterno, nombre: 'Control interno (notas, reportes)' },
  { valor: TipoDeDocumento.Nomina, nombre: 'Nómina (lista de raya, SUA, IMSS)' },
  { valor: TipoDeDocumento.Ticket, nombre: 'Ticket' },
  { valor: TipoDeDocumento.LeyLocal, nombre: 'Ley o reglamento (PDF)' },
  { valor: TipoDeDocumento.Otro, nombre: 'Otro' },
];

/** Adivina qué es un archivo por su extensión y nombre; el usuario lo corrige con un toque. */
export function tipoProbable(archivo: File): TipoParaAdjuntar {
  const nombre = archivo.name.toLowerCase();
  if (nombre.endsWith('.zip')) {
    return 'zip';
  }
  if (nombre.endsWith('.xml')) {
    return TipoDeDocumento.Cfdi;
  }
  // Un Excel es nómina o control interno (la bóveda no acepta Excel de otro tipo).
  if (nombre.endsWith('.xlsx')) {
    return NOMINA.test(nombre) ? TipoDeDocumento.Nomina : TipoDeDocumento.ControlInterno;
  }
  if (/constancia|csf|situaci[oó]n.?fiscal/.test(nombre)) {
    return 'csf';
  }
  // Antes que «estado»: «Ley de Hacienda del Estado…» es una ley, no un estado de cuenta.
  if (!archivo.type.startsWith('image/') && /(^|[^a-z])(ley|leyes|reglamento|bando|gaceta|c[oó]digo)([^a-z]|$)|peri[oó]dico.?oficial/.test(nombre)) {
    return TipoDeDocumento.LeyLocal;
  }
  if (NOMINA.test(nombre)) {
    return TipoDeDocumento.Nomina;
  }
  // Antes que el banco: «comprobante SPEI BBVA.pdf» es la transferencia, no el estado de cuenta.
  if (/transferencia|spei|comprobante|voucher|dep[oó]sito/.test(nombre)) {
    return TipoDeDocumento.ComprobanteDePago;
  }
  if (/estado|edo|cuenta|banc|bbva|banorte|santander|hsbc|banamex|scotia/.test(nombre)) {
    return TipoDeDocumento.EstadoDeCuenta;
  }
  if (/(^|[^a-z])(nota|vale|remisi[oó]n|control|corte|reporte)([^a-z]|$)/.test(nombre)) {
    return TipoDeDocumento.ControlInterno;
  }
  if (archivo.type.startsWith('image/')) {
    return TipoDeDocumento.Ticket;
  }
  return TipoDeDocumento.EstadoDeCuenta;
}

const NOMINA = /n[oó]mina|(^|[^a-z])raya([^a-z]|$)|(^|[^a-z])sua([^a-z]|$)|imss|incidencia|c[eé]dula/;

const HABLA_DE_LEY = /(^|[^a-záéíóúñ])(ley|leyes|reglamento|reglamentos|bando|gaceta|c[oó]digo|peri[oó]dico oficial|mis leyes)([^a-záéíóúñ]|$)/;

/**
 * Al mandar: si el clip adivinó por el nombre (un PDF «RCONSZCMO.pdf» sale como estado de cuenta) pero el mensaje dice que
 * es una ley o un reglamento, o el asistente acaba de pedir uno, se manda como ley. Lo que la persona eligió a mano no cambia.
 */
export function tipoAlMandar(archivo: File, tipo: TipoParaAdjuntar, aMano: boolean, texto: string, pidioLey: boolean): TipoParaAdjuntar {
  const esPdf = archivo.type === 'application/pdf' || archivo.name.toLowerCase().endsWith('.pdf');
  if (aMano || !esPdf || (tipo !== TipoDeDocumento.EstadoDeCuenta && tipo !== TipoDeDocumento.Otro)) {
    return tipo;
  }
  if (HABLA_DE_LEY.test(texto.toLowerCase())) {
    return TipoDeDocumento.LeyLocal;
  }
  // Si el asistente pidió el reglamento y el nombre no dice que sea de un banco.
  const deBanco = /estado|edo|cuenta|banc|bbva|banorte|santander|hsbc|banamex|scotia/.test(archivo.name.toLowerCase());
  return pidioLey && !deBanco ? TipoDeDocumento.LeyLocal : tipo;
}

/** ¿La última respuesta del asistente pidió una ley o reglamento? */
export function pidioUnaLey(ultimaRespuesta: string | undefined): boolean {
  const t = (ultimaRespuesta ?? '').toLowerCase();
  return /reglamento|ley de |bando/.test(t) && /m[aá]nd|p[aá]sa|clip|sube|«mis leyes»|mis leyes/.test(t);
}

/**
 * En la conversación de la cartera, los archivos van al cliente del que se viene hablando: el que nombra el mensaje más
 * reciente (el que se acaba de dar de alta, el que se pidió revisar). Si un mensaje nombra a varios, el más largo gana
 * («Abarrotes Luz Norte» antes que «Luz»). `null` si ninguno lo nombra: la persona lo elige.
 */
export function clienteMencionado(textosDelMasNuevo: string[], clientes: { id: string; nombre: string }[]): string | null {
  const llano = (s: string) => s.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase();
  const nombres = clientes
    .filter(c => c.nombre.trim().length >= 3)
    .map(c => ({ id: c.id, nombre: llano(c.nombre.trim()) }))
    .sort((a, b) => b.nombre.length - a.nombre.length);
  for (const texto of textosDelMasNuevo) {
    const t = llano(texto);
    const hallado = nombres.find(c => t.includes(c.nombre));
    if (hallado) {
      return hallado.id;
    }
  }
  return null;
}
