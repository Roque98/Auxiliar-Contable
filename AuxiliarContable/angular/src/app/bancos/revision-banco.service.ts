import { RestService } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

export type ClaseDeBanco = 'estado_de_cuenta' | 'reporte_de_movimientos' | 'transferencia' | 'reporte_personal' | 'inversiones' | 'otro';
export type TipoDeCuenta = 'debito' | 'credito' | 'sofipo' | 'inversion' | 'otro';
export type Signo = 'columnas' | 'abono_positivo' | 'abono_negativo';

export interface MovimientoRevisadoDto {
  fecha?: string | null;
  concepto: string;
  /** abono (entra) o cargo (sale). */
  naturaleza: 'abono' | 'cargo';
  importe: number;
  saldo?: number | null;
  editado: boolean;
  antes?: string | null;
}

export interface DatosDeLaCuenta {
  clase: ClaseDeBanco;
  tipoDeCuenta?: TipoDeCuenta | null;
  banco?: string | null;
  terminacion?: string | null;
  periodoInicial?: string | null;
  periodoFinal?: string | null;
  saldoInicial?: number | null;
  saldoFinal?: number | null;
  intereses?: number | null;
  pagoParaNoGenerarIntereses?: number | null;
  signo?: Signo | null;
}

export interface RevisionDeBancoDto extends DatosDeLaCuenta {
  documentoId: string;
  nombre: string;
  claseDetectada: ClaseDeBanco;
  movimientos: MovimientoRevisadoDto[];
  revisado: boolean;
  confirmada: boolean;
  correcciones: number;
  avisoDeLectura?: string | null;
  cuadraConElBanco: boolean;
  puedeEditar: boolean;
}

export interface GuardarRevisionDeBancoDto extends DatosDeLaCuenta {
  movimientos?: MovimientoRevisadoDto[] | null;
  confirmar: boolean;
}

export interface ArchivoDeBancoDto {
  documentoId: string;
  nombre: string;
  subido: string;
  clase: ClaseDeBanco;
  banco?: string | null;
  terminacion?: string | null;
  revisado: boolean;
  confirmada: boolean;
}

export const CLASES: { clave: ClaseDeBanco; titulo: string; ayuda: string; icono: string }[] = [
  { clave: 'estado_de_cuenta', titulo: 'Estado de cuenta', ayuda: 'El que te manda el banco cada mes (PDF).', icono: 'bi-file-earmark-text' },
  { clave: 'reporte_de_movimientos', titulo: 'Reporte de movimientos', ayuda: 'Lo que bajas de la banca en línea en cualquier fecha.', icono: 'bi-list-columns' },
  { clave: 'transferencia', titulo: 'Transferencia o pago', ayuda: 'El comprobante de una sola transferencia, SPEI o pago con tarjeta.', icono: 'bi-arrow-left-right' },
  { clave: 'reporte_personal', titulo: 'Reporte personal de movimientos', ayuda: 'Tu propia lista o captura de movimientos.', icono: 'bi-person-lines-fill' },
  { clave: 'inversiones', titulo: 'Reporte de inversiones', ayuda: 'Pagarés, fondos, CETES o la cuenta de inversión.', icono: 'bi-graph-up-arrow' },
  { clave: 'otro', titulo: 'Otra información de bancos', ayuda: 'Constancia de retenciones, aclaraciones, contratos de la cuenta…', icono: 'bi-three-dots' },
];

export const TIPOS_DE_CUENTA: { clave: TipoDeCuenta; titulo: string }[] = [
  { clave: 'debito', titulo: 'Débito o cheques' },
  { clave: 'credito', titulo: 'Tarjeta de crédito' },
  { clave: 'sofipo', titulo: 'SOFIPO o caja de ahorro' },
  { clave: 'inversion', titulo: 'Inversión' },
  { clave: 'otro', titulo: 'Otra' },
];

export const SIGNOS: { clave: Signo; titulo: string }[] = [
  { clave: 'columnas', titulo: 'En columnas separadas (depósitos / retiros, abonos / cargos)' },
  { clave: 'abono_positivo', titulo: 'En una sola columna: lo que entra con + y lo que sale con −' },
  { clave: 'abono_negativo', titulo: 'En una sola columna: lo que entra con − y lo que sale con + (como en tarjetas de crédito)' },
];

export const tituloDeClase = (c: ClaseDeBanco | string | null | undefined): string => CLASES.find(x => x.clave === c)?.titulo ?? 'Archivo de bancos';

@Injectable({ providedIn: 'root' })
export class RevisionBancoService {
  private readonly rest = inject(RestService);
  private readonly base = '/api/app/revision-de-bancos';
  private readonly opciones = { apiName: 'Default' };

  archivos(organizacionId: string): Observable<ArchivoDeBancoDto[]> {
    return this.rest.request<void, ArchivoDeBancoDto[]>({ method: 'GET', url: `${this.base}/archivos/${organizacionId}` }, this.opciones);
  }

  revision(organizacionId: string, documentoId: string): Observable<RevisionDeBancoDto> {
    return this.rest.request<void, RevisionDeBancoDto>(
      { method: 'GET', url: `${this.base}/revision`, params: { organizacionId, documentoId } }, this.opciones);
  }

  guardar(organizacionId: string, documentoId: string, datos: GuardarRevisionDeBancoDto): Observable<RevisionDeBancoDto> {
    return this.rest.request<GuardarRevisionDeBancoDto, RevisionDeBancoDto>(
      { method: 'POST', url: `${this.base}/guardar`, params: { organizacionId, documentoId }, body: datos }, this.opciones);
  }
}
