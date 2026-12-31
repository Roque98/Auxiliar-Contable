import { RestService } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export interface CuentaDelCatalogoDto {
  numCta: string;
  descripcion: string;
  codAgrup: string;
  subCtaDe: string | null;
  nivel: number;
  naturaleza: string;
}

export interface CatalogoContableDto {
  archivo: string | null;
  subidoUtc: string | null;
  inicioDeOperaciones: string | null;
  cuentas: CuentaDelCatalogoDto[];
  avisos: string[];
}

@Injectable({ providedIn: 'root' })
export class LibrosContablesService {
  private readonly rest = inject(RestService);

  /** Un Guid solo: va en la ruta. */
  catalogo(organizacionId: string): Observable<CatalogoContableDto> {
    return this.rest.request<void, CatalogoContableDto>(
      { method: 'GET', url: `/api/app/libros-contables/catalogo/${organizacionId}` }, { apiName: 'Default', skipHandleError: true });
  }
}
