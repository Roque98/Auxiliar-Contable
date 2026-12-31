import { RestService } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export interface ParteDeLaMezclaDto {
  tipo: string;
  nombre: string;
  porcentaje: number;
  importe: number;
  /** Cuentas donde quedó lo comprado. */
  cuentas: string[];
  isr: string;
  iva: string;
  fundamento: string;
}

export interface EnteDto {
  rfc: string;
  nombre: string;
  nombreComercial?: string | null;
  regimen?: string | null;
  codigoPostal?: string | null;
  domicilio?: string | null;
  actividad?: string | null;
  ligaDeFacturacion?: string | null;
  notas?: string | null;
  /** factura, constancia o manual. */
  origen: string;
  tieneConstancia: boolean;
  /** proveedor, cliente, le_debes, te_debe. */
  papeles: string[];
  comprasDelAnio: number;
  ventasDelAnio: number;
  leDebes: number;
  teDebe: number;
  mezcla: ParteDeLaMezclaDto[];
  loQueSeLeCompra: string[];
  loQueSeLeVende: string[];
  facturas: number;
  situacion69B?: string | null;
  nivel69B?: string | null;
  gobierno?: string | null;
  contratos: number;
}

export interface EntesDto {
  anio: number;
  mes: number;
  hayContabilidad: boolean;
  entes: EnteDto[];
  nuevosDeFacturas: number;
  avisos: string[];
}

export interface GuardarEnteDto {
  rfc: string;
  nombre: string;
  nombreComercial?: string | null;
  regimen?: string | null;
  codigoPostal?: string | null;
  domicilio?: string | null;
  actividad?: string | null;
  ligaDeFacturacion?: string | null;
  notas?: string | null;
}

/** «Mi negocio › Entes»: con quién opera el negocio, uno por RFC. */
@Injectable({ providedIn: 'root' })
export class EntesService {
  private readonly rest = inject(RestService);
  private readonly base = '/api/app/entes';
  private readonly api = { apiName: 'Default' };

  lista(organizacionId: string, anio: number, mes: number): Observable<EntesDto> {
    return this.rest.request<void, EntesDto>({ method: 'GET', url: this.base, params: { organizacionId, anio, mes } }, this.api);
  }

  guardar(organizacionId: string, ente: GuardarEnteDto): Observable<EnteDto> {
    return this.rest.request<GuardarEnteDto, EnteDto>({ method: 'POST', url: `${this.base}/guardar/${organizacionId}`, body: ente }, this.api);
  }

  /** Lee la constancia del SAT y da de alta o completa el ente; el PDF no se guarda. */
  leerConstancia(organizacionId: string, archivo: File): Observable<EnteDto> {
    const datos = new FormData();
    datos.append('archivo', archivo, archivo.name);
    return this.rest.request<FormData, EnteDto>({ method: 'POST', url: `${this.base}/leer-constancia/${organizacionId}`, body: datos }, this.api);
  }
}
