import { RestService } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export interface AcercaDelNegocioDto {
  texto: string;
  maxTexto: number;
  puedeEditar: boolean;
  actualizadoUtc?: string | null;
}

/** «Mi negocio»: lo que el cliente cuenta de su negocio; lo lee el asistente. */
@Injectable({ providedIn: 'root' })
export class AcercaDelNegocioService {
  private readonly rest = inject(RestService);
  private readonly base = '/api/app/acerca-del-negocio';
  private readonly api = { apiName: 'Default' };

  get(organizacionId: string): Observable<AcercaDelNegocioDto> {
    // ABP: un GetAsync(organizacionId) va sin sufijo y con el id en la consulta (?organizacionId=).
    return this.rest.request<void, AcercaDelNegocioDto>({ method: 'GET', url: this.base, params: { organizacionId } }, this.api);
  }

  guardar(organizacionId: string, texto: string): Observable<AcercaDelNegocioDto> {
    return this.rest.request<{ texto: string }, AcercaDelNegocioDto>(
      { method: 'POST', url: `${this.base}/guardar/${organizacionId}`, body: { texto } }, this.api);
  }
}
