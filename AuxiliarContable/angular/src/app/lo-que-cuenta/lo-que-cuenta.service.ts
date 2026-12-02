import { RestService } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';
import { Observable, shareReplay } from 'rxjs';

export interface CosaQueCuentaDto {
  id: string;
  tema: string;
  nombreDelTema: string;
  titulo: string;
  rfc?: string | null;
  texto: string;
  esNueva: boolean;
  /** pendiente, revisada, sin_revisar o no_aplica. */
  estadoDeRevision: string;
  revision?: string | null;
  clasificacion?: string | null;
  cuenta?: string | null;
  actualizadoUtc: string;
  /** «emisor» (le factura al cliente), «receptor» o null. */
  lado?: string | null;
  identificado?: TerceroDeLasFacturasDto | null;
  candidatos: TerceroDeLasFacturasDto[];
}

export interface TerceroDeLasFacturasDto {
  rfc: string;
  nombre: string;
  parecido: number;
  facturas: number;
  total: number;
}

export interface ConstanciaLeidaDto {
  rfc: string;
  nombre: string;
  regimen?: string | null;
  codigoPostal?: string | null;
}

export interface LoQueCuentaDto {
  cosas: CosaQueCuentaDto[];
  puedeEditar: boolean;
  maximo: number;
  maxTexto: number;
}

export interface TemaDto {
  clave: string;
  nombre: string;
  pregunta: string;
  agregar: string;
  conRfc: boolean;
  cuenta?: string | null;
}

export interface GrupoDeTemasDto {
  estado: string;
  seccion: string;
  temas: TemaDto[];
}

export interface GuardarCosaDto {
  id?: string | null;
  tema?: string | null;
  titulo: string;
  rfc?: string | null;
  texto: string;
}

/** «Mi negocio › Platícame de…»: lo que el cliente cuenta por tema (proveedores, clientes, acreedores, lo nuevo…). */
@Injectable({ providedIn: 'root' })
export class LoQueCuentaService {
  private readonly rest = inject(RestService);
  private readonly base = '/api/app/lo-que-cuenta';
  private readonly api = { apiName: 'Default' };
  private temas$?: Observable<GrupoDeTemasDto[]>;

  get(organizacionId: string): Observable<LoQueCuentaDto> {
    // ABP: un GetAsync(organizacionId) va sin sufijo y con el id en la consulta (?organizacionId=).
    return this.rest.request<void, LoQueCuentaDto>({ method: 'GET', url: this.base, params: { organizacionId } }, this.api);
  }

  /** Los temas no cambian: se piden una vez. */
  temas(): Observable<GrupoDeTemasDto[]> {
    this.temas$ ??= this.rest.request<void, GrupoDeTemasDto[]>({ method: 'GET', url: `${this.base}/temas` }, this.api).pipe(shareReplay(1));
    return this.temas$;
  }

  guardar(organizacionId: string, cosa: GuardarCosaDto): Observable<CosaQueCuentaDto> {
    return this.rest.request<GuardarCosaDto, CosaQueCuentaDto>(
      { method: 'POST', url: `${this.base}/guardar/${organizacionId}`, body: cosa }, this.api);
  }

  /** Lee la constancia de situación fiscal de un proveedor o cliente para prellenar; no se guarda. */
  leerConstancia(organizacionId: string, archivo: File): Observable<ConstanciaLeidaDto> {
    const datos = new FormData();
    datos.append('archivo', archivo, archivo.name);
    return this.rest.request<FormData, ConstanciaLeidaDto>(
      { method: 'POST', url: `${this.base}/leer-constancia/${organizacionId}`, body: datos }, this.api);
  }

  quitar(organizacionId: string, id: string): Observable<void> {
    // ABP: un parámetro llamado «id» va en la ruta antes del nombre del método.
    return this.rest.request<void, void>({ method: 'POST', url: `${this.base}/${id}/quitar/${organizacionId}` }, this.api);
  }
}
