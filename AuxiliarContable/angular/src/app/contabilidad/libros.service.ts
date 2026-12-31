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

export interface MovimientoManualDto {
  cuenta: string;
  nombre: string;
  texto: string;
  debe: number;
  haber: number;
}

export interface PolizaManualDto {
  id: string;
  tipo: string;
  numero: number;
  fecha: string;
  concepto: string;
  movimientos: MovimientoManualDto[];
}

export interface GuardarPolizaManualDto {
  id: string | null;
  tipo: string;
  fecha: string;
  concepto: string;
  movimientos: MovimientoManualDto[];
}

export interface RenglonDeKardexDto {
  fecha: string;
  movimiento: string;
  uuid: string | null;
  contraparte: string;
  cantidad: number;
  costoUnitario: number;
  existencia: number;
  saldo: number;
}

export interface ProductoDeInventarioDto {
  clave: string;
  descripcion: string;
  unidad: string;
  familia: string;
  clase: string;
  existenciaInicial: number;
  valorInicial: number;
  entradas: number;
  salidas: number;
  existenciaFinal: number;
  costoPromedio: number;
  valorFinal: number;
  costoDeVentas: number;
  importeVendido: number;
  negativo: boolean;
  kardex: RenglonDeKardexDto[];
}

export interface InventarioDto {
  anio: number;
  productos: ProductoDeInventarioDto[];
  avisos: string[];
}

@Injectable({ providedIn: 'root' })
export class LibrosContablesService {
  private readonly rest = inject(RestService);
  private readonly opciones = { apiName: 'Default', skipHandleError: true };

  /** Un Guid solo: va en la ruta. */
  catalogo(organizacionId: string): Observable<CatalogoContableDto> {
    return this.rest.request<void, CatalogoContableDto>(
      { method: 'GET', url: `/api/app/libros-contables/catalogo/${organizacionId}` }, this.opciones);
  }

  manuales(organizacionId: string, anio: number, mes: number): Observable<PolizaManualDto[]> {
    return this.rest.request<void, PolizaManualDto[]>(
      { method: 'GET', url: `/api/app/libros-contables/polizas-manuales/${organizacionId}`, params: { anio, mes } }, this.opciones);
  }

  guardar(organizacionId: string, p: GuardarPolizaManualDto): Observable<PolizaManualDto> {
    return this.rest.request<GuardarPolizaManualDto, PolizaManualDto>(
      { method: 'POST', url: `/api/app/libros-contables/guardar-poliza/${organizacionId}`, body: p }, this.opciones);
  }

  /** Dos Guid: van en la query. */
  borrar(organizacionId: string, polizaId: string): Observable<void> {
    return this.rest.request<void, void>(
      { method: 'POST', url: '/api/app/libros-contables/borrar-poliza', params: { organizacionId, polizaId } }, this.opciones);
  }

  inventario(organizacionId: string, anio: number, porClave: boolean): Observable<InventarioDto> {
    return this.rest.request<void, InventarioDto>(
      { method: 'GET', url: `/api/app/libros-contables/inventario/${organizacionId}`, params: { anio, porClave } }, this.opciones);
  }
}
