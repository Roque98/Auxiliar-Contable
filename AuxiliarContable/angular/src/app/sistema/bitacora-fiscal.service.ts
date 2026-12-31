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

@Injectable({ providedIn: 'root' })
export class BitacoraFiscalService {
  private readonly rest = inject(RestService);

  /** mes 0 = todo el año. ABP pone el cliente en la ruta (un Guid con números): /facturas/{organizacionId}?anio&mes. */
  facturas(organizacionId: string, anio: number, mes: number): Observable<BitacoraFiscalDto> {
    return this.rest.request<void, BitacoraFiscalDto>(
      { method: 'GET', url: `/api/app/bitacora-fiscal/facturas/${organizacionId}`, params: { anio, mes } }, { apiName: 'Default' });
  }

  /** Los cargos y abonos de las pólizas ya generadas (mes 0 = todo el año): /polizas/{organizacionId}?anio&mes. */
  polizas(organizacionId: string, anio: number, mes: number): Observable<BitacoraContableDto> {
    return this.rest.request<void, BitacoraContableDto>(
      { method: 'GET', url: `/api/app/bitacora-fiscal/polizas/${organizacionId}`, params: { anio, mes } }, { apiName: 'Default' });
  }
}
