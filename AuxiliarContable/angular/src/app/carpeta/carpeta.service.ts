import { RestService } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

/** Lo que dice el lomo y el índice de la carpeta. */
export interface CarpetaDelMesDto {
  cliente: string;
  anio: number;
  mes: number;
  estadosDeCuenta: number;
  ingresos: number;
  totalIngresos: number;
  egresos: number;
  totalEgresos: number;
  pendientes: number;
  documentos: number;
}

/** «Carpeta»: el registrador del mes para imprimir. */
@Injectable({ providedIn: 'root' })
export class CarpetaService {
  private readonly rest = inject(RestService);
  private readonly base = '/api/app/carpeta';
  private readonly api = { apiName: 'Default' };

  get(organizacionId: string, anio: number, mes: number): Observable<CarpetaDelMesDto> {
    // ABP: un GetAsync(organizacionId, …) va sin sufijo y con todo en la consulta.
    return this.rest.request<void, CarpetaDelMesDto>({ method: 'GET', url: this.base, params: { organizacionId, anio, mes } }, this.api);
  }

  pdf(organizacionId: string, anio: number, mes: number): Observable<Blob> {
    return this.rest.request<void, Blob>(
      { method: 'GET', url: `${this.base}/pdf/${organizacionId}`, params: { anio, mes }, responseType: 'blob' }, this.api);
  }
}
