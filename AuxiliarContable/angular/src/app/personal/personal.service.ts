import { RestService } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export interface PersonaDto {
  id: string;
  /** trabajador o candidato. */
  tipo: string;
  nombre: string;
  curp?: string | null;
  rfc?: string | null;
  nss?: string | null;
  puesto?: string | null;
  area?: string | null;
  domicilio?: string | null;
  telefono?: string | null;
  notas?: string | null;
  tipoDeContrato?: string | null;
  finDelContrato?: string | null;
  fechaIngreso?: string | null;
  fechaBaja?: string | null;
  /** por_contratar, a_prueba, capacitacion, determinado, indefinido, sin_dato o baja. */
  situacion: string;
  nacimiento?: string | null;
  edad?: number | null;
  sexo?: string | null;
  entidadDeNacimiento?: string | null;
  diasParaQueTermine?: number | null;
  contratos: number;
}

export interface PersonalDto {
  personas: PersonaDto[];
  avisos: string[];
  puedeEditar: boolean;
}

export interface DatosLaboralesDto {
  puesto?: string | null;
  areaDeTrabajo?: string | null;
  tipoDeContrato?: string | null;
  finDelContrato?: string | null;
  domicilio?: string | null;
}

export interface GuardarCandidatoDto {
  id?: string | null;
  nombre: string;
  curp?: string | null;
  rfc?: string | null;
  puesto?: string | null;
  areaDeTrabajo?: string | null;
  telefono?: string | null;
  domicilio?: string | null;
  notas?: string | null;
}

export interface OpcionDto {
  id: string;
  nombre: string;
}

export interface GuardarContratoDto {
  id?: string | null;
  titulo: string;
  contraparte: string;
  clase: string;
  rfc?: string | null;
  nombreDeLaContraparte?: string | null;
  trabajadorId?: string | null;
  inicio?: string | null;
  fin?: string | null;
  monto?: number | null;
  periodicidad?: string | null;
  documentoId?: string | null;
  notas?: string | null;
}

export interface ContratoDto extends GuardarContratoDto {
  id: string;
  nombreDelTrabajador?: string | null;
  nombreDelDocumento?: string | null;
  /** vigente, por_vencer, vencido o sin_fecha. */
  vigencia: string;
}

export interface ContratosDto {
  contratos: ContratoDto[];
  avisos: string[];
  puedeEditar: boolean;
  trabajadores: OpcionDto[];
}

/** «Mi negocio › Personal» y «› Contratos». ABP: con dos Guid (organización y otro id) los dos van en la consulta. */
@Injectable({ providedIn: 'root' })
export class PersonalService {
  private readonly rest = inject(RestService);
  private readonly api = { apiName: 'Default' };

  personal(organizacionId: string): Observable<PersonalDto> {
    return this.rest.request<void, PersonalDto>({ method: 'GET', url: '/api/app/personal', params: { organizacionId } }, this.api);
  }

  guardarDatosLaborales(organizacionId: string, trabajadorId: string, datos: DatosLaboralesDto): Observable<PersonaDto> {
    return this.rest.request<DatosLaboralesDto, PersonaDto>(
      { method: 'POST', url: '/api/app/personal/guardar-datos-laborales', params: { organizacionId, trabajadorId }, body: datos }, this.api);
  }

  guardarCandidato(organizacionId: string, c: GuardarCandidatoDto): Observable<PersonaDto> {
    return this.rest.request<GuardarCandidatoDto, PersonaDto>(
      { method: 'POST', url: `/api/app/personal/guardar-candidato/${organizacionId}`, body: c }, this.api);
  }

  quitarCandidato(organizacionId: string, candidatoId: string): Observable<void> {
    return this.rest.request<void, void>(
      { method: 'POST', url: '/api/app/personal/quitar-candidato', params: { organizacionId, candidatoId } }, this.api);
  }

  contratos(organizacionId: string): Observable<ContratosDto> {
    return this.rest.request<void, ContratosDto>({ method: 'GET', url: '/api/app/contratos', params: { organizacionId } }, this.api);
  }

  guardarContrato(organizacionId: string, c: GuardarContratoDto): Observable<ContratoDto> {
    return this.rest.request<GuardarContratoDto, ContratoDto>(
      { method: 'POST', url: `/api/app/contratos/guardar/${organizacionId}`, body: c }, this.api);
  }

  quitarContrato(organizacionId: string, contratoId: string): Observable<void> {
    return this.rest.request<void, void>(
      { method: 'POST', url: '/api/app/contratos/quitar', params: { organizacionId, contratoId } }, this.api);
  }
}
