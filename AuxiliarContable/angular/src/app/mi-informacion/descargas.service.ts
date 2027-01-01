import { RestService } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export interface PedidoDeDescarga {
  anio: number;
  mes: number;
  diaDesde?: number | null;
  diaHasta?: number | null;
  emitidas: boolean;
  recibidas: boolean;
  rfc?: string | null;
  contrasena?: string | null;
  consentimiento?: boolean;
  nota?: string | null;
}

export interface FacturasDelMesEnElSistema {
  mes: number;
  emitidas: number;
  recibidas: number;
  sinLeer: number;
  canceladas: number;
  ultimaUtc: string | null;
}

export interface PedidoAlDespacho {
  id: string;
  texto: string;
  estado: 'Pendiente' | 'Atendida' | 'Rechazada' | string;
  respuesta: string | null;
  creadoUtc: string;
  atendidoUtc: string | null;
}

export interface DescargaAutomatica {
  id: string;
  anio: number;
  mes: number;
  emitidas: boolean;
  desde: string;
  hasta: string;
  automatica: boolean;
  estado: 'EnProceso' | 'Descargada' | 'SinFacturas' | 'Rechazada' | string;
  mensaje: string | null;
  numeroCfdis: number;
  nuevas: number;
  repetidas: number;
  rechazadas: number;
  solicitadaUtc: string;
  terminadaUtc: string | null;
}

export interface DescargasDelCliente {
  anio: number;
  tieneCiec: boolean;
  rfcDeLaCiec: string | null;
  automaticaDisponible: boolean;
  problemaDeLaAutomatica: string | null;
  aviso: string | null;
  meses: FacturasDelMesEnElSistema[];
  pedidos: PedidoAlDespacho[];
  automaticas: DescargaAutomatica[];
}

/** «Mi información › Facturas»: Descargador SAT (con la contraseña del SAT) y descarga automática (con la e.firma). */
@Injectable({ providedIn: 'root' })
export class DescargasService {
  private readonly rest = inject(RestService);
  private readonly base = '/api/app/descargas-del-cliente';

  get(organizacionId: string, anio: number): Observable<DescargasDelCliente> {
    return this.rest.request<void, DescargasDelCliente>({ method: 'GET', url: `${this.base}/${organizacionId}`, params: { anio } }, { apiName: 'Default' });
  }

  pedirAlDespacho(organizacionId: string, p: PedidoDeDescarga): Observable<DescargasDelCliente> {
    return this.rest.request<PedidoDeDescarga, DescargasDelCliente>(
      { method: 'POST', url: `${this.base}/pedir-al-despacho/${organizacionId}`, body: p }, { apiName: 'Default' });
  }

  descargarAhora(organizacionId: string, p: PedidoDeDescarga): Observable<DescargasDelCliente> {
    return this.rest.request<PedidoDeDescarga, DescargasDelCliente>(
      { method: 'POST', url: `${this.base}/descargar-ahora/${organizacionId}`, body: p }, { apiName: 'Default' });
  }

  revisar(organizacionId: string, anio: number): Observable<DescargasDelCliente> {
    return this.rest.request<void, DescargasDelCliente>(
      { method: 'POST', url: `${this.base}/revisar/${organizacionId}`, params: { anio } }, { apiName: 'Default' });
  }
}

/** Cómo se lee el estado de una descarga automática. */
export function estadoDeLaAutomatica(d: DescargaAutomatica): string {
  switch (d.estado) {
    case 'EnProceso': return 'El SAT la está armando';
    case 'Descargada': return d.nuevas === 0 && d.repetidas > 0 ? 'Bajada: ya las tenías todas' : 'Bajada';
    case 'SinFacturas': return 'El SAT no tiene facturas en esas fechas';
    case 'Rechazada': return 'El SAT no la aceptó';
    default: return d.estado;
  }
}

/** Los días de un mes (para los selects de «del día… al día…»). */
export function diasDelMes(anio: number, mes: number): number[] {
  return Array.from({ length: new Date(anio, mes, 0).getDate() }, (_, i) => i + 1);
}
