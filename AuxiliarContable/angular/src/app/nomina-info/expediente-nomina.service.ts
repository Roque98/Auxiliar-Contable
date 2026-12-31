import { RestService } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export interface TrabajadorDelExpedienteDto { id: string; nombre: string; rfc?: string | null; puesto?: string | null; activo: boolean }

export interface DocumentoDeNominaDto {
  documentoId: string;
  nombre: string;
  fecha: string;
  /** null = «Información en general». */
  trabajadorId?: string | null;
  materia: string;
  detalle?: string | null;
  periodo?: string | null;
  fundamento?: string | null;
  /** sistema, usuario o cfdi. */
  origen: 'sistema' | 'usuario' | 'cfdi';
  nota?: string | null;
  importe?: number | null;
}

export interface ExpedienteDeNominaDto {
  anio: number;
  trabajadores: TrabajadorDelExpedienteDto[];
  documentos: DocumentoDeNominaDto[];
  puedeEditar: boolean;
}

export interface ClasificarDocumentoDeNominaDto {
  materia: string;
  detalle?: string | null;
  periodo?: string | null;
  trabajadores: string[];
  nota?: string | null;
}

export const MATERIAS: { clave: string; titulo: string; ayuda: string }[] = [
  { clave: 'lft', titulo: 'LFT', ayuda: 'Lista de raya, recibos, incidencias, contratos y prestaciones' },
  { clave: 'lisr', titulo: 'LISR', ayuda: 'Recibos timbrados, ISR retenido y constancias' },
  { clave: 'imss', titulo: 'IMSS', ayuda: 'IDSE, SIPARE, SUA, incapacidades y riesgos' },
  { clave: 'infonavit', titulo: 'INFONAVIT', ayuda: 'Aportaciones y créditos de vivienda' },
  { clave: 'fonacot', titulo: 'FONACOT', ayuda: 'Descuentos de créditos FONACOT' },
  { clave: 'prevision_social', titulo: 'Previsión social', ayuda: 'Secretaría del Trabajo: capacitación (DC-3), comisiones, NOM-035' },
  { clave: 'otros', titulo: 'Otros', ayuda: 'Lo demás que afecte a la nómina' },
];

export const tituloDeMateria = (c: string): string => MATERIAS.find(m => m.clave === c)?.titulo ?? c;

/** `ExpedienteDeNominaAppService`: la nómina por trabajador con su fundamento. */
@Injectable({ providedIn: 'root' })
export class ExpedienteNominaService {
  private readonly rest = inject(RestService);
  private readonly base = '/api/app/expediente-de-nomina';
  private readonly api = { apiName: 'Default', skipHandleError: true };

  expediente(organizacionId: string, anio: number): Observable<ExpedienteDeNominaDto> {
    return this.rest.request<void, ExpedienteDeNominaDto>({ method: 'GET', url: `${this.base}/expediente/${organizacionId}`, params: { anio } }, this.api);
  }

  clasificar(organizacionId: string, documentoId: string, c: ClasificarDocumentoDeNominaDto): Observable<ExpedienteDeNominaDto> {
    return this.rest.request<ClasificarDocumentoDeNominaDto, ExpedienteDeNominaDto>(
      { method: 'POST', url: `${this.base}/clasificar`, params: { organizacionId, documentoId }, body: c }, this.api);
  }
}
