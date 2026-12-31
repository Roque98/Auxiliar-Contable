import { RestService } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export interface IvaPorTasaDto { tasa: string; base: number; iva: number; }

export interface FacturaFiscalDto {
  documentoId: string;
  uuid: string | null;
  fecha: string | null;
  sentido: 'emitida' | 'recibida';
  tipo: string;
  serieFolio: string | null;
  contraparteRfc: string;
  contraparteNombre: string | null;
  regimenEmisor: string | null;
  usoCfdi: string | null;
  metodoPago: string | null;
  formaPago: string | null;
  moneda: string;
  tipoDeCambio: number;
  subTotal: number;
  descuento: number;
  total: number;
  tasas: IvaPorTasaDto[];
  baseExenta: number;
  baseNoObjeto: number;
  ivaRetenido: number;
  isrRetenido: number;
  ieps: number;
  proporcion: number | null;
  tratamientos: string[];
  primerConcepto: string | null;
  conceptos: number;
  documentosPagados: number;
  /** El PDF que se subió con el mismo UUID. */
  pdfId?: string | null;
}

export interface BitacoraFiscalDto {
  anio: number;
  mes: number;
  rfcDelCliente: string | null;
  facturas: FacturaFiscalDto[];
  sinLeer: number;
  recortada: boolean;
}

export interface RenglonContableDto {
  mes: number;
  operacion: string;
  tipo: string;
  numero: number;
  fecha: string;
  concepto: string;
  uuid: string | null;
  categoria: string | null;
  rfc: string | null;
  forma: string | null;
  cuenta: string;
  nombre: string;
  debe: number;
  haber: number;
  texto: string;
}

export interface BitacoraContableDto {
  anio: number;
  mes: number;
  mesesSinPolizas: number[];
  renglones: RenglonContableDto[];
}

export interface FacturaPagadaDto {
  uuid: string;
  serieFolio: string | null;
  parcialidad: number | null;
  saldoAnterior: number;
  pagado: number;
  saldoInsoluto: number;
  documentoId: string | null;
  pdfId: string | null;
}

export interface PagoDelComplementoDto {
  fecha: string | null;
  forma: string | null;
  moneda: string | null;
  monto: number;
  facturas: FacturaPagadaDto[];
}

export interface ComplementoDto {
  documentoId: string;
  pdfId: string | null;
  uuid: string | null;
  fecha: string | null;
  sentido: 'emitido' | 'recibido';
  contraparteRfc: string;
  contraparteNombre: string | null;
  pagos: PagoDelComplementoDto[];
}

export interface ComplementosDelMesDto {
  anio: number;
  mes: number;
  complementos: ComplementoDto[];
  recortada: boolean;
}

@Injectable({ providedIn: 'root' })
export class BitacoraFiscalService {
  private readonly rest = inject(RestService);

  /** mes 0 = todo el año. ABP pone el cliente en la ruta (un Guid con números): /facturas/{organizacionId}?anio&mes. */
  facturas(organizacionId: string, anio: number, mes: number): Observable<BitacoraFiscalDto> {
    return this.rest.request<void, BitacoraFiscalDto>(
      { method: 'GET', url: `/api/app/bitacora-fiscal/facturas/${organizacionId}`, params: { anio, mes } }, { apiName: 'Default' });
  }

  /** Lo informativo: los complementos de pago del mes con las facturas que pagan. */
  complementos(organizacionId: string, anio: number, mes: number): Observable<ComplementosDelMesDto> {
    return this.rest.request<void, ComplementosDelMesDto>(
      { method: 'GET', url: `/api/app/bitacora-fiscal/complementos/${organizacionId}`, params: { anio, mes } }, { apiName: 'Default' });
  }

  /** Los complementos del mes con sus XML y PDF (y los de las facturas que pagan) en un .zip. */
  complementosZip(organizacionId: string, anio: number, mes: number): Observable<Blob> {
    return this.rest.request<void, Blob>(
      { method: 'GET', url: `/api/app/bitacora-fiscal/complementos-zip/${organizacionId}`, params: { anio, mes }, responseType: 'blob' }, { apiName: 'Default' });
  }

  /** Los cargos y abonos de las pólizas ya generadas (mes 0 = todo el año): /polizas/{organizacionId}?anio&mes. */
  polizas(organizacionId: string, anio: number, mes: number): Observable<BitacoraContableDto> {
    return this.rest.request<void, BitacoraContableDto>(
      { method: 'GET', url: `/api/app/bitacora-fiscal/polizas/${organizacionId}`, params: { anio, mes } }, { apiName: 'Default' });
  }
}
