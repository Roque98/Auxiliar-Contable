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
}

export interface BitacoraFiscalDto {
  anio: number;
  mes: number;
  rfcDelCliente: string | null;
  facturas: FacturaFiscalDto[];
  sinLeer: number;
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
}
