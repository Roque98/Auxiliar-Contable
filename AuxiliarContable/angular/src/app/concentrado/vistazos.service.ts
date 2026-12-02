import { RestService } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';
import { Observable, shareReplay } from 'rxjs';

export interface VistazoDto {
  clave: string;
  nombre: string;
  grupo: string;
  explicacion: string;
  saldo: number;
  saldoAnterior: number;
  aumentos: number;
  disminuciones: number;
  cuentas: string[];
}

export interface VistazoRapidoDto {
  anio: number;
  mes: number;
  hayContabilidad: boolean;
  loQueTienes: number;
  loQueTienesAntes: number;
  loQueDebes: number;
  loQueDebesAntes: number;
  vistazos: VistazoDto[];
  porOmision: boolean;
  puedeElegir: boolean;
  maximo: number;
  avisos: string[];
}

export interface GrupoDeVistazosDto {
  grupo: string;
  seccion?: string | null;
  vistazos: { clave: string; nombre: string; explicacion: string }[];
}

/** «Vistazo rápido»: lo que tiene y debe el cliente y los vistazos que eligió del catálogo. */
@Injectable({ providedIn: 'root' })
export class VistazosService {
  private readonly rest = inject(RestService);
  private readonly base = '/api/app/vistazos';
  private readonly api = { apiName: 'Default' };
  private catalogo$?: Observable<GrupoDeVistazosDto[]>;

  get(organizacionId: string, anio: number, mes: number): Observable<VistazoRapidoDto> {
    // ABP: un GetAsync(organizacionId, …) va sin sufijo y con todo en la consulta.
    return this.rest.request<void, VistazoRapidoDto>({ method: 'GET', url: this.base, params: { organizacionId, anio, mes } }, this.api);
  }

  catalogo(): Observable<GrupoDeVistazosDto[]> {
    this.catalogo$ ??= this.rest.request<void, GrupoDeVistazosDto[]>({ method: 'GET', url: `${this.base}/catalogo` }, this.api).pipe(shareReplay(1));
    return this.catalogo$;
  }

  agregar(organizacionId: string, anio: number, mes: number, clave: string): Observable<VistazoRapidoDto> {
    return this.rest.request<void, VistazoRapidoDto>(
      { method: 'POST', url: `${this.base}/agregar/${organizacionId}`, params: { anio, mes, clave } }, this.api);
  }

  quitar(organizacionId: string, anio: number, mes: number, clave: string): Observable<VistazoRapidoDto> {
    return this.rest.request<void, VistazoRapidoDto>(
      { method: 'POST', url: `${this.base}/quitar/${organizacionId}`, params: { anio, mes, clave } }, this.api);
  }
}
