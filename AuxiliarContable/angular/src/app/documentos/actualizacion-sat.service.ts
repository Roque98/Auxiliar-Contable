import { RestService } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export interface ActualizacionDelSatDto {
  automatica: boolean;
  porQueNo?: string | null;
  ultimaUtc?: string | null;
  /** nunca, en_proceso, al_dia, sin_facturas o fallo. */
  estado: 'nunca' | 'en_proceso' | 'al_dia' | 'sin_facturas' | 'fallo';
  detalle?: string | null;
  nuevas: number;
  proximaUtc?: string | null;
}

/** `ActualizacionDelSatAppService`: cuándo se bajaron las facturas del SAT y cómo salió (cada 8 horas). */
@Injectable({ providedIn: 'root' })
export class ActualizacionSatService {
  private readonly rest = inject(RestService);

  obtener(organizacionId: string): Observable<ActualizacionDelSatDto> {
    return this.rest.request<void, ActualizacionDelSatDto>(
      { method: 'GET', url: '/api/app/actualizacion-del-sat', params: { organizacionId } }, { apiName: 'Default', skipHandleError: true });
  }
}
