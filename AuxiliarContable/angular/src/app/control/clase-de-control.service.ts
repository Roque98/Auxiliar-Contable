import { RestService } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export interface ClaseDeControlDto {
  documentoId: string;
  nombre: string;
  claseDetectada: string;
  clase?: string | null;
  loQueLei?: string | null;
}

/** `ClaseDeControlAppService`: qué es cada archivo de control interno. */
@Injectable({ providedIn: 'root' })
export class ClaseDeControlService {
  private readonly rest = inject(RestService);
  private readonly base = '/api/app/clase-de-control';
  private readonly api = { apiName: 'Default', skipHandleError: true };

  obtener(organizacionId: string, documentoId: string): Observable<ClaseDeControlDto> {
    return this.rest.request<void, ClaseDeControlDto>({ method: 'GET', url: `${this.base}/clase`, params: { organizacionId, documentoId } }, this.api);
  }

  clasificar(organizacionId: string, documentoId: string, clase: string): Observable<ClaseDeControlDto> {
    return this.rest.request<void, ClaseDeControlDto>(
      { method: 'POST', url: `${this.base}/clasificar`, params: { organizacionId, documentoId, clase } }, this.api);
  }
}
