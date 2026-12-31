import { RestService } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export interface NotaDelDofDto {
  codNota: number;
  fecha: string;
  edicion: string;
  organismo: string;
  titulo: string;
  materia: string;
  accion: string;
  relevancia: number;
  leyes: string[];
  motivo: string;
  liga: string;
}

export interface NotasDelDofDto {
  desde: string;
  hasta: string;
  ultimaLeida: string | null;
  notas: NotaDelDofDto[];
}

@Injectable({ providedIn: 'root' })
export class DofService {
  private readonly rest = inject(RestService);

  /** Sin Guid en la firma: todo va en la consulta. */
  notas(desde: string, hasta: string, relevanciaMinima: number): Observable<NotasDelDofDto> {
    return this.rest.request<void, NotasDelDofDto>(
      { method: 'GET', url: '/api/app/dof/notas', params: { desde, hasta, relevanciaMinima } }, { apiName: 'Default' });
  }
}
