import { RestService } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export interface GuardarEstablecimientoDto {
  id?: string | null;
  nombre: string;
  /** matriz, sucursal, bodega, oficina u otro. */
  tipo: string;
  domicilio?: string | null;
  codigoPostal?: string | null;
  municipio?: string | null;
  estado?: string | null;
  apertura?: string | null;
  cierre?: string | null;
  avisoAlSat: boolean;
  notas?: string | null;
}

export interface EstablecimientoDto extends GuardarEstablecimientoDto {
  id: string;
  abierto: boolean;
}

export interface EstablecimientosDto {
  establecimientos: EstablecimientoDto[];
  domicilioFiscal?: string | null;
  codigoPostalFiscal?: string | null;
  avisos: string[];
  puedeEditar: boolean;
}

export const TIPOS_DE_ESTABLECIMIENTO = [
  { clave: 'matriz', etiqueta: 'Matriz' },
  { clave: 'sucursal', etiqueta: 'Sucursal' },
  { clave: 'bodega', etiqueta: 'Bodega' },
  { clave: 'oficina', etiqueta: 'Oficina' },
  { clave: 'otro', etiqueta: 'Otro' },
];

@Injectable({ providedIn: 'root' })
export class EstablecimientosService {
  private readonly rest = inject(RestService);
  private readonly api = { apiName: 'Default' };

  lista(organizacionId: string): Observable<EstablecimientosDto> {
    return this.rest.request<void, EstablecimientosDto>({ method: 'GET', url: '/api/app/establecimientos', params: { organizacionId } }, this.api);
  }

  guardar(organizacionId: string, e: GuardarEstablecimientoDto): Observable<EstablecimientoDto> {
    return this.rest.request<GuardarEstablecimientoDto, EstablecimientoDto>(
      { method: 'POST', url: `/api/app/establecimientos/guardar/${organizacionId}`, body: e }, this.api);
  }

  quitar(organizacionId: string, establecimientoId: string): Observable<void> {
    return this.rest.request<void, void>(
      { method: 'POST', url: '/api/app/establecimientos/quitar', params: { organizacionId, establecimientoId } }, this.api);
  }
}
