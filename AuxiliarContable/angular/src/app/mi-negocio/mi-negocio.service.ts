import { RestService } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { RubroContableDto } from '../concentrado/concentrado.service';

export interface SeccionDelBalanceDto {
  clave: 'activo' | 'pasivo' | 'capital';
  nombre: string;
  explicacion: string;
  total: number;
  rubros: RubroContableDto[];
}

export interface BalanceGeneralDto {
  anio: number;
  mes: number;
  hayContabilidad: boolean;
  desde: string;
  mesesConPolizas: number;
  ultimaContabilizacionUtc?: string | null;
  activo: number;
  pasivo: number;
  capital: number;
  diferencia: number;
  secciones: SeccionDelBalanceDto[];
  avisos: string[];
}

export interface ListaSatDto {
  disponible: boolean;
  corte?: string | null;
  pagina: string;
}

export interface ProveedorResumenDto {
  rfc: string;
  nombre: string;
  comprasDelAnio: number;
  saldo: number;
  concentracion: number;
  tipo: string;
  tipoNombre: string;
  diasPromedioDePago?: number | null;
  porcentajeACredito: number;
  situacion69B?: string | null;
  nivel69B?: 'grave' | 'alerta' | 'informativo' | null;
}

export interface ProveedoresDto {
  anio: number;
  mes: number;
  hayContabilidad: boolean;
  comprasDelAnio: number;
  saldoTotal: number;
  proveedores: ProveedorResumenDto[];
  lista69B: ListaSatDto;
  avisos: string[];
}

export interface OperacionConProveedorDto {
  fecha: string;
  poliza: string;
  concepto: string;
  tipo: 'compra' | 'pago' | 'otro';
  forma?: 'credito' | 'contado' | null;
  importe: number;
  total?: number | null;
  uuid?: string | null;
  archivo?: string | null;
}

export interface FichaDeProveedorDto extends ProveedorResumenDto {
  anio: number;
  mes: number;
  lugar: number;
  deCuantos: number;
  comprasACredito: number;
  comprasDeContado: number;
  pagadoEnElAnio: number;
  explicacion69B?: string | null;
  antiguedad: { tramo: string; importe: number }[];
  porMes: { periodo: string; compras: number; pagos: number }[];
  clasificacion: { tipo: string; nombre: string; explicacion: string; importe: number; porcentaje: number; cuentas: string[] }[];
  operaciones: OperacionConProveedorDto[];
  operacionesRecortadas: boolean;
  lista69B: ListaSatDto;
  avisos: string[];
}

export interface ProductoCompradoDto {
  clave: string;
  claveUnidad: string;
  unidad: string;
  descripcion: string;
  cantidad: number;
  total: number;
  promedio: number;
  minimo: number;
  maximo: number;
  primero: number;
  ultimo: number;
  primeraFecha: string;
  ultimaFecha: string;
  variacion: number;
  ahorroPosible: number;
  proveedores: { rfc: string; nombre: string; cantidad: number; total: number; promedio: number; ultimo: number; ultimaFecha: string; elMejor: boolean }[];
  referencia?: { clientes: number; mediana: number; p25: number; p75: number; comparacion: 'arriba' | 'en_rango' | 'abajo' } | null;
}

export interface PreciosDto {
  anio: number;
  mes: number;
  desde: string;
  hasta: string;
  rfc?: string | null;
  hayRenglones: boolean;
  ahorroPosible: number;
  minimoDeClientes: number;
  productos: ProductoCompradoDto[];
  productosRecortados: boolean;
  avisos: string[];
}

/** «Mi negocio»: el balance general vivo y la ficha de cada proveedor. */
@Injectable({ providedIn: 'root' })
export class MiNegocioService {
  private readonly rest = inject(RestService);
  private readonly base = '/api/app/mi-negocio';
  private readonly api = { apiName: 'Default' };

  balance(organizacionId: string, anio: number, mes: number): Observable<BalanceGeneralDto> {
    return this.rest.request<void, BalanceGeneralDto>({ method: 'GET', url: `${this.base}/balance/${organizacionId}`, params: { anio, mes } }, this.api);
  }

  proveedores(organizacionId: string, anio: number, mes: number): Observable<ProveedoresDto> {
    return this.rest.request<void, ProveedoresDto>({ method: 'GET', url: `${this.base}/proveedores/${organizacionId}`, params: { anio, mes } }, this.api);
  }

  precios(organizacionId: string, anio: number, mes: number, rfc?: string | null): Observable<PreciosDto> {
    const params: Record<string, string | number> = { anio, mes };
    if (rfc) {
      params['rfc'] = rfc;
    }
    return this.rest.request<void, PreciosDto>({ method: 'GET', url: `${this.base}/precios/${organizacionId}`, params }, this.api);
  }

  proveedor(organizacionId: string, anio: number, mes: number, rfc: string): Observable<FichaDeProveedorDto> {
    return this.rest.request<void, FichaDeProveedorDto>({ method: 'GET', url: `${this.base}/proveedor/${organizacionId}`, params: { anio, mes, rfc } }, this.api);
  }
}
