import { RestService } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { RenglonContableDto } from '../sistema/bitacora-fiscal.service';

export interface RenglonDelPapel {
  concepto: string;
  importe?: number | null;
  fundamento: string;
  /** renglon, subtotal, resultado, tasa (en %), factor o nota. */
  tipo: string;
  /** ingresos, deducciones, iva_cobrado, iva_acreditable, retenciones, retenciones_a_terceros_isr/iva (null: no se baja). */
  detalle?: string | null;
}

export interface AdeudoAnteriorDto {
  mes: number;
  periodo: string;
  impuesto: number;
  pagado: number;
  limite: string;
  mesesDeAtraso: number;
  factor: number;
  actualizacion: number;
  recargos: number;
  total: number;
  fundamento: string;
}

export interface PagoDeObligacionDto {
  id: string;
  anio: number;
  mes: number;
  clave: string;
  importe: number;
  fechaDePago: string;
  nota?: string | null;
}

export interface ObligacionLocalDto {
  titulo: string;
  valor?: string | null;
  condicion?: string | null;
  periodicidad?: string | null;
  fechaLimite?: string | null;
  fundamento: string;
  tipo: string;
}

export interface ObligacionFiscalDto {
  clave: string;
  nombre: string;
  nivel: 'federal' | 'estatal';
  descripcion: string;
  periodo: string;
  limite?: string | null;
  limiteAproximado: boolean;
  impuesto?: number | null;
  aFavor: number;
  pagado: number;
  adeudos: AdeudoAnteriorDto[];
  actualizacion: number;
  recargos: number;
  total: number;
  /** por_pagar, vencido, pagado, a_favor, sin_impuesto, sin_calcular o en_curso. */
  estado: string;
  renglones: RenglonDelPapel[];
  fundamento: string;
  nota?: string | null;
  pagos: PagoDeObligacionDto[];
}

export interface DeudasFiscalesDto {
  anio: number;
  mes: number;
  calculado: boolean;
  calculadoUtc?: string | null;
  actualizando: boolean;
  error?: string | null;
  puedeRegistrarPagos: boolean;
  regimen?: string | null;
  claseDelCalculo?: string | null;
  totalAPagar: number;
  obligaciones: ObligacionFiscalDto[];
  noAplican: string[];
  avisos: string[];
  /** Lo que el despacho aceptó de las leyes que subió el cliente («Mis leyes»): sin importe calculado. */
  obligacionesLocales?: ObligacionLocalDto[];
  fuente: { facturas: number; canceladas: number; ultimaFacturaUtc?: string | null; periodosDeNomina: number; supuestos: string[] };
}

export interface FacturaResumenDto {
  uuid: string;
  fecha: string;
  rfc: string;
  nombre: string;
  concepto: string;
  total: number;
  importe: number;
  estado: string;
  motivo?: string | null;
}

export interface GrupoDeFacturasDto {
  clave: string;
  titulo: string;
  descripcion: string;
  importe: number;
  facturas: FacturaResumenDto[];
  /** Cómo se reparten (contado/crédito, uso del CFDI, motivo, tasa…). */
  subgrupos?: GrupoDeFacturasDto[];
}

export interface DetalleDeRenglonDto {
  detalle: string;
  titulo: string;
  explicacion: string;
  soloDelMes: boolean;
  grupos: GrupoDeFacturasDto[];
}

export interface MotivoDelCalculo {
  regla: string;
  /** requisito, ley, inversion, indispensable, revisar o personal. */
  clase: string;
  hipotesis: string;
  articulo: string;
  resultado: string;
  concepto: string;
  importe?: number | null;
  noDeducible?: number | null;
  solucion: string;
  pregunta: string;
  explicacion?: string | null;
}

export interface FacturaDelCalculo {
  uuid: string;
  fecha: string;
  rfc: string;
  nombre: string;
  tipo: string;
  metodo: string;
  forma: string;
  uso: string;
  total: number;
  base: number;
  iva: number;
  acumulable: number;
  deducible: number;
  ivaAcreditable: number;
  retIsr: number;
  retIva: number;
  estado: string;
  motivos: MotivoDelCalculo[];
  meses: string[];
  concepto: string;
}

export interface PapelDelMesDto {
  anio: number;
  mes: number;
  calculado: boolean;
  explicacion: string;
  ingresos: GrupoDeFacturasDto[];
  egresos: GrupoDeFacturasDto[];
}

export interface RenglonPorTasaDto {
  /** 16, 8, 7, 0, exento, no_objeto o sin_xml. */
  tasa: string;
  titulo: string;
  base: number;
  iva: number;
  facturas: number;
}

export interface IvaPorTasaDelMesDto {
  anio: number;
  mes: number;
  calculado: boolean;
  cobrado: RenglonPorTasaDto[];
  pagado: RenglonPorTasaDto[];
  proporcion: number | null;
  explicacion: string;
}

export interface FilaDelPapelDto {
  concepto: string;
  fundamento: string;
  tipo: string;
  detalle?: string | null;
  /** Enero en el índice 0; null si ese mes no trae el renglón. */
  importes: (number | null)[];
}

export interface PapelDeImpuestoDto {
  clave: string;
  nombre: string;
  /** Provisional que acumula desde enero (todos los meses) o mensual definitivo (solo el mes). */
  acumulativo: boolean;
  explicacion: string;
  filas: FilaDelPapelDto[];
}

export interface PapelDelAnioDto {
  anio: number;
  mes: number;
  calculado: boolean;
  actualizando: boolean;
  regimen?: string | null;
  impuestos: PapelDeImpuestoDto[];
}

export interface FacturaExplicadaDto {
  factura: FacturaDelCalculo;
  lado: 'ingreso' | 'deduccion';
  resumen: string;
  regimen?: string | null;
  origen?: { documentoId: string; archivo: string; entroUtc: string; quien: string; estatusSat?: string | null; estatusSatUtc?: string | null; pdfId?: string | null } | null;
  /** Cargos y abonos de las pólizas del año con este UUID (solo el despacho). */
  polizas?: RenglonContableDto[];
}

export interface RegistrarPagoDto {
  anio: number;
  mes: number;
  clave: string;
  importe: number;
  fechaDePago: string;
  nota?: string | null;
}

export interface SaldoDeCuentaDto {
  clave: string;
  nombre: string;
  cuentaPropia?: string | null;
  nombrePropio?: string | null;
  saldo: number;
}

export interface RubroContableDto {
  clave: string;
  nombre: string;
  grupo: string;
  nif: string;
  saldo: number;
  /** En el balance comparativo: el saldo del cierre anterior. */
  saldoAnterior?: number | null;
  virtual: boolean;
  cuentas: SaldoDeCuentaDto[];
}

export interface RubrosContablesDto {
  seccion: string;
  titulo: string;
  explicacion: string;
  anio: number;
  mes: number;
  total: number;
  rubros: RubroContableDto[];
  avisos: string[];
  hayContabilidad: boolean;
  desde: string;
  mesesConPolizas: number;
  ultimaContabilizacionUtc?: string | null;
}

export interface MovimientoDeCuentaDto {
  fecha: string;
  poliza: string;
  concepto: string;
  cuenta: string;
  texto: string;
  rfc?: string | null;
  uuid?: string | null;
  debe: number;
  haber: number;
  archivo?: string | null;
  entroUtc?: string | null;
}

/** Una póliza completa: todos sus renglones y si cuadra. */
export interface PolizaDetalladaDto {
  poliza: string;
  tipo: string;
  numero: number;
  fecha: string;
  concepto: string;
  uuid?: string | null;
  rfc?: string | null;
  total?: number | null;
  forma?: string | null;
  renglones: { cuenta: string; nombre: string; texto: string; debe: number; haber: number }[];
  totalDebe: number;
  totalHaber: number;
  cuadra: boolean;
}

export interface PataDelSoporteDto {
  que: string;
  estado: 'ligada' | 'no_hay' | 'pendiente';
  detalle?: string | null;
  documentoId?: string | null;
  archivo?: string | null;
  tipoMime?: string | null;
  factura?: {
    serie?: string | null; folio?: string | null; fecha?: string | null; tipo?: string | null;
    emisorRfc?: string | null; emisorNombre?: string | null; receptorRfc?: string | null; receptorNombre?: string | null;
    subTotal?: string | null; total?: string | null; formaPago?: string | null; metodoPago?: string | null; conceptos: string[];
  } | null;
}

/** Con qué se hizo una póliza: la operación y sus tres patas, o qué es (nómina, cierre…). */
export interface SoporteDePolizaDto {
  poliza: string;
  origen: 'operacion' | 'factura' | 'nomina' | 'cierre' | 'otro';
  explicacion: string;
  fecha?: string | null;
  sentido?: string | null;
  importe?: number | null;
  descripcion?: string | null;
  contraparte?: string | null;
  patas: PataDelSoporteDto[];
}

export interface CuentaContableDto {
  clave: string;
  nombre: string;
  nif: string;
  naturaleza: string;
  saldoInicial: number;
  cargos: number;
  abonos: number;
  saldoFinal: number;
  subcuentas: SaldoDeCuentaDto[];
  terceros: { rfc: string; nombre: string; saldo: number; movimientos: number }[];
  movimientos: MovimientoDeCuentaDto[];
  movimientosRecortados: boolean;
}

/** La hoja concentrado del cliente: deudas fiscales y pestañas contables. */
@Injectable({ providedIn: 'root' })
export class ConcentradoService {
  private readonly rest = inject(RestService);
  private readonly base = '/api/app/concentrado';
  private readonly api = { apiName: 'Default' };

  /** El papel del mes como se mandaba en Excel: ingresos y egresos con sus facturas. */
  papelDelMes(organizacionId: string, anio: number, mes: number): Observable<PapelDelMesDto> {
    return this.rest.request<void, PapelDelMesDto>({ method: 'GET', url: `${this.base}/papel-del-mes/${organizacionId}`, params: { anio, mes } }, this.api);
  }

  /** Lo cobrado y pagado del mes por tasa de IVA y la proporción del art. 5o-V LIVA. */
  ivaPorTasa(organizacionId: string, anio: number, mes: number): Observable<IvaPorTasaDelMesDto> {
    return this.rest.request<void, IvaPorTasaDelMesDto>({ method: 'GET', url: `${this.base}/iva-por-tasa/${organizacionId}`, params: { anio, mes } }, this.api);
  }

  /** El papel de trabajo del ISR, IVA e IEPS: un renglón por concepto y una columna por mes (enero al mes pedido). */
  papelDelAnio(organizacionId: string, anio: number, mes: number): Observable<PapelDelAnioDto> {
    return this.rest.request<void, PapelDelAnioDto>({ method: 'GET', url: `${this.base}/papel-del-anio/${organizacionId}`, params: { anio, mes } }, this.api);
  }

  deudasFiscales(organizacionId: string, anio: number, mes: number): Observable<DeudasFiscalesDto> {
    return this.rest.request<void, DeudasFiscalesDto>({ method: 'GET', url: `${this.base}/deudas-fiscales/${organizacionId}`, params: { anio, mes } }, this.api);
  }

  detalle(organizacionId: string, anio: number, mes: number, detalle: string, soloDelMes: boolean): Observable<DetalleDeRenglonDto> {
    return this.rest.request<void, DetalleDeRenglonDto>({ method: 'GET', url: `${this.base}/detalle/${organizacionId}`, params: { anio, mes, detalle, soloDelMes } }, this.api);
  }

  factura(organizacionId: string, anio: number, mes: number, uuid: string): Observable<FacturaExplicadaDto> {
    return this.rest.request<void, FacturaExplicadaDto>({ method: 'GET', url: `${this.base}/factura/${organizacionId}`, params: { anio, mes, uuid } }, this.api);
  }

  rubros(organizacionId: string, anio: number, mes: number, seccion: string): Observable<RubrosContablesDto> {
    return this.rest.request<void, RubrosContablesDto>({ method: 'GET', url: `${this.base}/rubros/${organizacionId}`, params: { anio, mes, seccion } }, this.api);
  }

  poliza(organizacionId: string, anio: number, mes: number, poliza: string): Observable<PolizaDetalladaDto> {
    return this.rest.request<void, PolizaDetalladaDto>({ method: 'GET', url: `${this.base}/poliza/${organizacionId}`, params: { anio, mes, poliza } }, this.api);
  }

  soporteDePoliza(organizacionId: string, anio: number, mes: number, poliza: string): Observable<SoporteDePolizaDto> {
    return this.rest.request<void, SoporteDePolizaDto>({ method: 'GET', url: `${this.base}/soporte-de-poliza/${organizacionId}`, params: { anio, mes, poliza } }, this.api);
  }

  soporteDeFactura(organizacionId: string, uuid: string): Observable<SoporteDePolizaDto> {
    return this.rest.request<void, SoporteDePolizaDto>({ method: 'GET', url: `${this.base}/soporte-de-factura/${organizacionId}`, params: { uuid } }, this.api);
  }

  cuenta(organizacionId: string, anio: number, mes: number, cuenta: string): Observable<CuentaContableDto> {
    return this.rest.request<void, CuentaContableDto>({ method: 'GET', url: `${this.base}/cuenta/${organizacionId}`, params: { anio, mes, cuenta } }, this.api);
  }

  registrarPago(organizacionId: string, dto: RegistrarPagoDto): Observable<PagoDeObligacionDto> {
    return this.rest.request<RegistrarPagoDto, PagoDeObligacionDto>({ method: 'POST', url: `${this.base}/registrar-pago/${organizacionId}`, body: dto }, this.api);
  }

  borrarPago(organizacionId: string, pagoId: string): Observable<void> {
    return this.rest.request<void, void>({ method: 'POST', url: `${this.base}/borrar-pago`, params: { organizacionId, pagoId } }, this.api);
  }
}
