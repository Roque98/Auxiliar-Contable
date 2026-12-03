import { RestService } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { RubroContableDto } from '../concentrado/concentrado.service';

export interface SeccionDelBalanceDto {
  clave: 'activo' | 'pasivo' | 'capital';
  nombre: string;
  explicacion: string;
  total: number;
  totalAnterior?: number | null;
  rubros: RubroContableDto[];
  grupos: GrupoDelBalanceDto[];
}

export interface GrupoDelBalanceDto {
  nombre: string;
  total: number;
  totalAnterior?: number | null;
  normas: NormaDelBalanceDto[];
}

export interface NormaDelBalanceDto {
  clave: string;
  nombre: string;
  saldo: number;
  saldoAnterior?: number | null;
  tambienAplica: string[];
  rubros: RubroContableDto[];
}

export interface FichaNifDto {
  clave: string;
  nombre: string;
  que: string;
  reconoce: string;
  valua: string;
  presenta: string;
  revela: string;
  citas: string[];
  relacionadas: string[];
  nota: string;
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
  /** Si hay periodo anterior para comparar, y cuál es. */
  hayAnterior: boolean;
  anterior: string;
  activoAnterior?: number | null;
  pasivoAnterior?: number | null;
  capitalAnterior?: number | null;
  secciones: SeccionDelBalanceDto[];
  catalogo: 'propio' | 'sat';
  catalogoArchivo?: string | null;
  porActividad: string[];
  fichas: Record<string, FichaNifDto>;
  avisos: string[];
}

/** El estado de resultado integral con la estructura de la NIF B-3 (por función), del mes y acumulado del año. */
export interface EstadoDeResultadosDto {
  anio: number;
  mes: number;
  hayContabilidad: boolean;
  mesesConPolizas: number;
  renglones: RenglonDeResultadosDto[];
  ventasNetas: number;
  utilidadBruta: number;
  utilidadDeOperacion: number;
  utilidadAntesDeImpuestos: number;
  utilidadNeta: number;
  utilidadNetaDelMes: number;
  margenNeto?: number | null;
  /** Si hay periodo anterior para comparar, y cuál es. */
  hayAnterior: boolean;
  anterior: string;
  ventasNetasAnterior?: number | null;
  utilidadNetaAnterior?: number | null;
  catalogo: 'propio' | 'sat';
  catalogoArchivo?: string | null;
  porActividad: string[];
  fichas: Record<string, FichaNifDto>;
  avisos: string[];
}

export interface RenglonDeResultadosDto {
  clave: string;
  nombre: string;
  explicacion: string;
  /** Nivel de utilidad (subtotal), sin cuentas. */
  nivel: boolean;
  /** Costo o gasto que se resta. */
  resta: boolean;
  delMes: number;
  acumulado: number;
  acumuladoAnterior?: number | null;
  porcentajeDeVentas?: number | null;
  normas: NormaDelBalanceDto[];
}

/** El estado de flujos de efectivo (NIF B-2): método directo con sus pólizas y la conciliación del indirecto. */
export interface FlujosDeEfectivoDto {
  anio: number;
  mes: number;
  hayContabilidad: boolean;
  desde: string;
  efectivoAlInicio: number;
  operacion: number;
  inversion: number;
  excedente: number;
  financiamiento: number;
  incrementoNeto: number;
  efectivoAlFinal: number;
  incrementoDelMes: number;
  /** Si hay periodo anterior para comparar, y cuál es. */
  hayAnterior: boolean;
  anterior: string;
  efectivoAlInicioAnterior?: number | null;
  excedenteAnterior?: number | null;
  incrementoNetoAnterior?: number | null;
  efectivoAlFinalAnterior?: number | null;
  actividades: ActividadDeFlujoDto[];
  indirecto: { nombre: string; importe: number }[];
  fichas: Record<string, FichaNifDto>;
  avisos: string[];
}

export interface ActividadDeFlujoDto {
  clave: 'operacion' | 'inversion' | 'financiamiento';
  nombre: string;
  explicacion: string;
  total: number;
  delMes: number;
  totalAnterior?: number | null;
  conceptos: ConceptoDelEstadoDeFlujosDto[];
}

export interface ConceptoDelEstadoDeFlujosDto {
  nombre: string;
  importe: number;
  delMes: number;
  importeAnterior?: number | null;
  polizas: { fecha: string; poliza: string; concepto: string; importe: number }[];
  totalDePolizas: number;
}

/** El estado de cambios en el capital contable (NIF B-4): de los saldos iniciales a los finales de cada rubro. */
export interface CambiosEnElCapitalDto {
  anio: number;
  mes: number;
  hayContabilidad: boolean;
  desde: string;
  columnas: { clave: string; nombre: string; grupo: string; explicacion: string }[];
  renglones: RenglonDeCapitalDto[];
  capitalAlInicio: number;
  movimientosDePropietarios: number;
  resultadoIntegral: number;
  capitalAlFinal: number;
  capitalDelBalance: number;
  /** Si hay periodo anterior para comparar, y cuál es. */
  hayAnterior: boolean;
  anterior: string;
  fichas: Record<string, FichaNifDto>;
  avisos: string[];
}

export interface RenglonDeCapitalDto {
  clave: string;
  nombre: string;
  seccion: 'saldo' | 'ajustes' | 'propietarios' | 'reservas' | 'integral';
  explicacion: string;
  nivel: boolean;
  /** Un importe por columna, en el orden de las columnas. */
  importes: number[];
  total: number;
  totalAnterior?: number | null;
  polizas: { fecha: string; poliza: string; concepto: string; importe: number }[];
  totalDePolizas: number;
}

/** El estado de actividades de una no lucrativa (NIF B-16): ingresos, gastos y cambio neto por tipo de patrimonio. */
export interface EstadoDeActividadesDto {
  anio: number;
  mes: number;
  hayContabilidad: boolean;
  desde: string;
  esNoLucrativa: boolean;
  porFuncion: boolean;
  secciones: {
    clave: string;
    nombre: string;
    explicacion: string;
    renglones: { clave: string; nombre: string; clase: string; importe: number; importeAnterior?: number | null; polizas: { fecha: string; poliza: string; concepto: string; importe: number }[]; totalDePolizas: number }[];
    cambioNeto: number;
    nombreDelCambio: string;
    patrimonioAlInicio: number;
    patrimonioAlFinal: number;
    cambioNetoAnterior?: number | null;
    patrimonioAlFinalAnterior?: number | null;
  }[];
  cambioNetoTotal: number;
  hayAnterior: boolean;
  anterior: string;
  cambioNetoTotalAnterior?: number | null;
  patrimonioAlFinalAnterior?: number | null;
  patrimonioAlInicio: number;
  patrimonioAlFinal: number;
  patrimonioDelBalance: number;
  restricciones: RestriccionesDelPatrimonioDto;
  fichas: Record<string, FichaNifDto>;
  avisos: string[];
}

/** Cuentas (o prefijos) de patrimonio restringido y de gastos de programas, como las dice el despacho. */
export interface RestriccionesDelPatrimonioDto {
  temporales: string[];
  permanentes: string[];
  deProgramas: string[];
  nota?: string | null;
}

/** Las notas a los estados financieros: lo que sale de la contabilidad y lo que falta que escriba el despacho. */
export interface NotasDto {
  anio: number;
  mes: number;
  hayContabilidad: boolean;
  anteriorDelBalance: string;
  anteriorDelPeriodo: string;
  notas: NotaDto[];
  /** Cuántos puntos «por completar» siguen sin texto. */
  faltan: number;
  porRevisar: string[];
}

/** Un punto «por completar»: la pregunta y lo que ya escribió el despacho (si viene de otro ejercicio, de cuál). */
export interface PendienteDeNotaDto {
  clave: string;
  pregunta: string;
  texto?: string | null;
  deAnio?: number | null;
  porEjercicio: boolean;
}

export interface NotaDto {
  numero: number;
  titulo: string;
  normas: string;
  parrafos: string[];
  tabla: { concepto: string; actual: number; anterior?: number | null; total: boolean }[];
  porCompletar: PendienteDeNotaDto[];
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
  /** A, B o C (Pareto de las compras del año). */
  clase: string;
  diasPromedioDePago?: number | null;
  porcentajeACredito: number;
  situacion69B?: string | null;
  nivel69B?: 'grave' | 'alerta' | 'informativo' | null;
}

export interface PermisoDto {
  clave: string; nombre: string; autoridad: string; periodicidad: string; concepto: string;
  umaMin?: number | null; umaMax?: number | null; pesosMin?: number | null; pesosMax?: number | null; fundamento: string;
  sinCuota: boolean; soloSiVendeAlcohol: boolean; nota?: string | null;
}

export interface RegistroDePermisoDto {
  id: string; clave: string; nombre: string; folio?: string | null; emitido?: string | null; vence?: string | null; limite?: string | null;
  dias?: number | null; estado: 'vencido' | 'por_vencer' | 'vigente' | 'sin_fecha'; documentoId?: string | null; capturadoPor: string;
  confirmado: boolean; nota?: string | null; atendida: boolean;
}

export interface GuardarRegistroDePermisoDto {
  id?: string | null; clave: string; nombre?: string | null; folio?: string | null; emitido?: string | null; vence?: string | null;
  documentoId?: string | null; nota?: string | null; atendida?: boolean;
}

/** Qué permisos le tocan al negocio por su giro y su municipio (por ahora Morelos). */
export interface PermisosDelNegocioDto {
  cubierto: boolean; nota?: string | null; estado: string; municipioInegi?: string | null; municipio?: string | null;
  municipioDelDomicilio: boolean; giro?: string | null; giroNombre?: string | null; actividad?: string | null; uma: number;
  municipales: PermisoDto[]; estatales: PermisoDto[]; aperturaSinAlcoholUma?: number | null; aperturaConAlcoholUma?: number | null;
  impactoAmbiental?: string | null; temasAparte?: string | null; fuente: string;
  giros: { clave: string; nombre: string }[]; municipios: { clave: string; nombre: string }[];
  registros: RegistroDePermisoDto[]; puedeEditar: boolean; esDespacho: boolean; compraAlcohol: boolean; tieneLicenciaDeAlcohol: boolean;
  sinRegistro: string[];
}

/** El mapa de riesgos del cliente: un semáforo por riesgo, lo rojo primero. */
export interface MapaDeRiesgosDto {
  anio: number;
  mes: number;
  riesgos: { clave: string; nombre: string; nivel: 'rojo' | 'ambar' | 'verde' | 'sin_datos'; senal: string; queHacer: string; pestana: string }[];
}

export interface ProveedoresDto {
  anio: number;
  mes: number;
  hayContabilidad: boolean;
  comprasDelAnio: number;
  saldoTotal: number;
  proveedores: ProveedorResumenDto[];
  dependencia?: DependenciaDto | null;
  /** Facturas de compra que podrían estar repetidas (mismo proveedor e importe, a pocos días). */
  /** Gastos que se repiten cada mes con el mismo proveedor y casi por lo mismo (suelen ser un contrato). */
  recurrentes: { rfc: string; nombre: string; concepto: string; meses: number; importeTipico: number; totalDelPeriodo: number; primerMes: string; ultimoMes: string }[];
  posiblesDuplicados: { rfc: string; nombre: string; importe: number; fecha1: string; uuid1: string; fecha2: string; uuid2: string }[];
  lista69B: ListaSatDto;
  avisos: string[];
}

/** Qué tanto depende el negocio de pocos clientes o proveedores (HHI de 0 a 10,000 y Pareto ABC). */
export interface DependenciaDto {
  hhi: number;
  nivel: 'baja' | 'moderada' | 'alta';
  equivale: number;
  principal: number;
  principalNombre: string;
  cinco: number;
  cuantos: number;
  claseA: number;
  claseB: number;
  claseC: number;
  publicoEnGeneral: number;
}

export interface OperacionConProveedorDto {
  fecha: string;
  poliza: string;
  concepto: string;
  tipo: 'compra' | 'pago' | 'venta' | 'cobro' | 'renta' | 'deposito' | 'otro';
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

export interface ClienteResumenDto {
  rfc: string;
  nombre: string;
  ventasDelAnio: number;
  saldo: number;
  concentracion: number;
  diasPromedioDeCobro?: number | null;
  porcentajeACredito: number;
  vencido: number;
  publicoEnGeneral: boolean;
  /** A, B o C (Pareto de las ventas del año); vacío para el público en general. */
  clase: string;
  situacion69B?: string | null;
  nivel69B?: 'grave' | 'alerta' | 'informativo' | null;
}

export interface ClientesDto {
  anio: number;
  mes: number;
  hayContabilidad: boolean;
  ventasDelAnio: number;
  saldoTotal: number;
  vencido: number;
  clientes: ClienteResumenDto[];
  dependencia?: DependenciaDto | null;
  lista69B: ListaSatDto;
  /** Ventas facturadas sin inflación (INPC de Banxico): últimos doce meses contra los doce anteriores. */
  ventasReales?: {
    estado: string; nota?: string | null; ultimosDoceNominal: number; anterioresDoceNominal: number; crecimientoNominal: number;
    ultimosDoceReal: number; anterioresDoceReal: number; crecimientoReal: number; inflacion: number; mesDelIndice: string;
    meses: { periodo: string; nominal: number; real: number }[];
  } | null;
  /** Ventas a gobierno y cuánto tarda en pagar contra el plazo de ley. */
  gobierno?: {
    ventas: number; porcentaje: number; porNivel: Record<string, number>; saldo: number; vencido: number; diasPromedio?: number | null;
    plazoDeLey: number; fundamentoDelPlazo: string;
    clientes: { rfc: string; nombre: string; nivel: string; declarado: boolean; ventas: number; porcentaje: number; saldo: number; vencido: number; diasDeCobro?: number | null; diasDeMas?: number | null }[];
  } | null;
  avisos: string[];
}

export interface FichaDeClienteDto extends ClienteResumenDto {
  anio: number;
  mes: number;
  lugar: number;
  deCuantos: number;
  ventasACredito: number;
  ventasDeContado: number;
  cobradoEnElAnio: number;
  explicacion69B?: string | null;
  antiguedad: { tramo: string; importe: number }[];
  /** compras = ventas del mes, pagos = cobros del mes. */
  porMes: { periodo: string; compras: number; pagos: number }[];
  operaciones: OperacionConProveedorDto[];
  operacionesRecortadas: boolean;
  lista69B: ListaSatDto;
  avisos: string[];
}

export interface ArrendamientosDto {
  anio: number;
  mes: number;
  hayContabilidad: boolean;
  esPersonaMoral: boolean;
  rentaDelAnio: number;
  rentaMensual: number;
  arrendadores: ArrendadorDto[];
  locales: { local: string; rentaMensual: number; arrendadores: number }[];
  declaracion: DeclaracionDeRentasDto;
  lista69B: ListaSatDto;
  avisos: string[];
}

export interface ArrendadorDeclaradoDto {
  rfc: string;
  nombre?: string | null;
  local?: string | null;
  relacion?: 'familiar' | 'socio' | 'grupo' | null;
}

export interface DeclaracionDeRentasDto {
  sinRenta?: 'propio' | 'casa' | 'prestado' | null;
  nota?: string | null;
  arrendadores: ArrendadorDeclaradoDto[];
  cuentas: string[];
}

export interface ArrendadorDto {
  rfc: string;
  nombre: string;
  personaFisica: boolean;
  declarado: boolean;
  local?: string | null;
  relacion?: string | null;
  parteRelacionada: boolean;
  rentaDelAnio: number;
  enCosto: number;
  enGasto: number;
  rentaVigente: number;
  ultimoMes: string;
  aumento?: number | null;
  mesesSinRenta: string[];
  ivaDelAnio: number;
  retencionIsr: number;
  retencionIva: number;
  retencionIsrEsperada: number;
  retencionIvaEsperada: number;
  resico: boolean;
  saldo: number;
  deposito: number;
  pagadoEnElAnio: number;
  situacion69B?: string | null;
  nivel69B?: string | null;
  porMes: { periodo: string; renta: number }[];
  operaciones: OperacionConProveedorDto[];
  avisos: string[];
}

export interface InventariosDto {
  anio: number;
  mes: number;
  hayContabilidad: boolean;
  hayInventario: boolean;
  saldo: number;
  estimacion: number;
  saldoNeto: number;
  cuentas: { clave: string; nombre: string; saldo: number }[];
  porMes: { periodo: string; entradas: number; salidas: number; saldo: number; costoDeVentas: number; ventas: number }[];
  costoDeVentasDelAnio: number;
  ventasDelAnio: number;
  margenBruto?: number | null;
  inventarioPromedio: number;
  rotacion?: number | null;
  diasDeInventario?: number | null;
  diasDeCobro?: number | null;
  diasDePago?: number | null;
  cicloDelDinero?: number | null;
  hayRenglones: boolean;
  productos: ProductoDeInventarioDto[];
  productosRecortados: boolean;
  lentoMovimiento: number;
  valorLentoMovimiento: number;
  diasDeLentoMovimiento: number;
  avisos: string[];
}

export interface ProductoDeInventarioDto {
  clave: string;
  claveUnidad: string;
  unidad: string;
  descripcion: string;
  comprado: number;
  costoPromedio: number;
  vendido: number;
  precioPromedio: number;
  margen?: number | null;
  existencia: number;
  valorDeExistencia: number;
  ultimaCompra: string;
  ultimaVenta?: string | null;
  diasSinVender: number;
  lentoMovimiento: boolean;
}

export interface MonedaExtranjeraDto {
  desde: string;
  hasta: string;
  comprasPesos: number;
  ventasPesos: number;
  porcentajeDeCompras: number;
  porcentajeDeVentas: number;
  monedas: {
    moneda: string;
    comprasOriginal: number;
    ventasOriginal: number;
    comprasPesos: number;
    ventasPesos: number;
    tipoDeCambioPromedio: number;
    /** Ventas − compras en esa moneda. */
    posicion: number;
    /** Pesos que cambiaría el margen si esa moneda sube 10 %. */
    sensibilidad: number;
  }[];
}

export interface BancosDelNegocioDto {
  anio: number;
  mes: number;
  hayContabilidad: boolean;
  saldo: number;
  saldoCaja: number;
  saldoBancos: number;
  gastoDiario: number;
  diasDeEfectivo?: number | null;
  comisiones: number;
  intereses: number;
  porPagar: number;
  porPagarVencido: number;
  porCobrar: number;
  porCobrarVencido: number;
  porMes: { periodo: string; entradas: number; salidas: number; saldo: number }[];
  salidas: { concepto: string; importe: number; porcentaje: number }[];
  entradas: { concepto: string; importe: number; porcentaje: number }[];
  mesConciliado?: string | null;
  conciliadaUtc?: string | null;
  cuentas: { banco: string; cuenta: string; tipo: string; periodo?: string | null; saldoFinal?: number | null; cuadra: boolean; movimientos: number; conciliados: number; sinFactura: number; importeSinFactura: number }[];
  sinFactura: { fecha?: string | null; banco: string; concepto: string; contraparte: string; importe: number; entrada: boolean }[];
  /** Compras y ventas en otra moneda de los últimos doce meses (de los CFDI); null si todo es en pesos. */
  monedaExtranjera?: MonedaExtranjeraDto | null;
  /** Seguros pagados en los últimos doce meses, por ramo y aseguradora (de la clave SAT de las facturas recibidas). */
  seguros: { ramo: string; aseguradora: string; pagado: number; facturas: number; ultimoPago: string }[];
  /** Las próximas 13 semanas al ritmo de los últimos tres meses (y si el cliente principal comprara la mitad). */
  proyeccion?: {
    entradaSemanal: number; salidaSemanal: number; entradaSemanalPresion: number; principalPorcentaje: number; principalNombre: string;
    semanas: { inicio: string; normal: number; presion: number }[]; enRojoNormal?: string | null; enRojoPresion?: string | null;
  } | null;
  /** Utilidad de operación al mes y el pago de crédito que deja una cobertura (DSCR) de 1.25. */
  capacidad?: { utilidadDeOperacionMensual: number; meses: number; dscrMinimo: number; pagoMaximo: number } | null;
  avisos: string[];
}

export interface PreciosDto {
  lado: 'compras' | 'ventas';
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

/** Si es no lucrativa (NIF B-16) y por qué: decide qué estados financieros se enseñan. */
export interface TipoDeEntidadDto {
  esNoLucrativa: boolean;
  porque: string;
}

/** «Estados financieros» y «Mi negocio»: el balance general vivo y la ficha de cada proveedor. */
@Injectable({ providedIn: 'root' })
export class MiNegocioService {
  private readonly rest = inject(RestService);
  private readonly base = '/api/app/mi-negocio';
  private readonly api = { apiName: 'Default' };

  tipoDeEntidad(organizacionId: string): Observable<TipoDeEntidadDto> {
    return this.rest.request<void, TipoDeEntidadDto>({ method: 'GET', url: `${this.base}/tipo-de-entidad/${organizacionId}` }, this.api);
  }

  notas(organizacionId: string, anio: number, mes: number): Observable<NotasDto> {
    return this.rest.request<void, NotasDto>({ method: 'GET', url: `${this.base}/notas/${organizacionId}`, params: { anio, mes } }, this.api);
  }

  actividades(organizacionId: string, anio: number, mes: number): Observable<EstadoDeActividadesDto> {
    return this.rest.request<void, EstadoDeActividadesDto>({ method: 'GET', url: `${this.base}/actividades/${organizacionId}`, params: { anio, mes } }, this.api);
  }

  guardarRestricciones(organizacionId: string, r: RestriccionesDelPatrimonioDto): Observable<RestriccionesDelPatrimonioDto> {
    return this.rest.request<RestriccionesDelPatrimonioDto, RestriccionesDelPatrimonioDto>(
      { method: 'POST', url: `${this.base}/guardar-restricciones/${organizacionId}`, body: r }, this.api);
  }

  capital(organizacionId: string, anio: number, mes: number): Observable<CambiosEnElCapitalDto> {
    return this.rest.request<void, CambiosEnElCapitalDto>({ method: 'GET', url: `${this.base}/capital/${organizacionId}`, params: { anio, mes } }, this.api);
  }

  flujos(organizacionId: string, anio: number, mes: number): Observable<FlujosDeEfectivoDto> {
    return this.rest.request<void, FlujosDeEfectivoDto>({ method: 'GET', url: `${this.base}/flujos/${organizacionId}`, params: { anio, mes } }, this.api);
  }

  resultados(organizacionId: string, anio: number, mes: number): Observable<EstadoDeResultadosDto> {
    return this.rest.request<void, EstadoDeResultadosDto>({ method: 'GET', url: `${this.base}/resultados/${organizacionId}`, params: { anio, mes } }, this.api);
  }

  balance(organizacionId: string, anio: number, mes: number): Observable<BalanceGeneralDto> {
    return this.rest.request<void, BalanceGeneralDto>({ method: 'GET', url: `${this.base}/balance/${organizacionId}`, params: { anio, mes } }, this.api);
  }

  proveedores(organizacionId: string, anio: number, mes: number): Observable<ProveedoresDto> {
    return this.rest.request<void, ProveedoresDto>({ method: 'GET', url: `${this.base}/proveedores/${organizacionId}`, params: { anio, mes } }, this.api);
  }

  permisos(organizacionId: string, giro?: string | null, municipio?: string | null): Observable<PermisosDelNegocioDto> {
    const params: Record<string, string> = {};
    if (giro) params['giro'] = giro;
    if (municipio) params['municipio'] = municipio;
    return this.rest.request<void, PermisosDelNegocioDto>({ method: 'GET', url: `/api/app/permisos/${organizacionId}`, params }, this.api);
  }

  elegirGiroYMunicipio(organizacionId: string, giro: string | null, municipio: string | null): Observable<PermisosDelNegocioDto> {
    return this.rest.request<unknown, PermisosDelNegocioDto>({ method: 'POST', url: `/api/app/permisos/elegir/${organizacionId}`, body: { giro, municipio } }, this.api);
  }

  guardarRegistroDePermiso(organizacionId: string, registro: GuardarRegistroDePermisoDto): Observable<PermisosDelNegocioDto> {
    return this.rest.request<GuardarRegistroDePermisoDto, PermisosDelNegocioDto>(
      { method: 'POST', url: `/api/app/permisos/guardar-registro/${organizacionId}`, body: registro }, this.api);
  }

  confirmarRegistroDePermiso(organizacionId: string, registroId: string): Observable<PermisosDelNegocioDto> {
    return this.rest.request<void, PermisosDelNegocioDto>({ method: 'POST', url: `/api/app/permisos/confirmar-registro`, params: { organizacionId, registroId } }, this.api);
  }

  quitarRegistroDePermiso(organizacionId: string, registroId: string): Observable<PermisosDelNegocioDto> {
    return this.rest.request<void, PermisosDelNegocioDto>({ method: 'POST', url: `/api/app/permisos/quitar-registro`, params: { organizacionId, registroId } }, this.api);
  }

  marcarGobierno(organizacionId: string, anio: number, mes: number, rfc: string, nivel: string): Observable<ClientesDto> {
    return this.rest.request<unknown, ClientesDto>(
      { method: 'POST', url: `${this.base}/marcar-gobierno/${organizacionId}`, params: { anio, mes }, body: { rfc, nivel } }, this.api);
  }

  riesgos(organizacionId: string, anio: number, mes: number): Observable<MapaDeRiesgosDto> {
    return this.rest.request<void, MapaDeRiesgosDto>({ method: 'GET', url: `${this.base}/riesgos/${organizacionId}`, params: { anio, mes } }, this.api);
  }

  bancos(organizacionId: string, anio: number, mes: number): Observable<BancosDelNegocioDto> {
    return this.rest.request<void, BancosDelNegocioDto>({ method: 'GET', url: `${this.base}/bancos/${organizacionId}`, params: { anio, mes } }, this.api);
  }

  arrendamientos(organizacionId: string, anio: number, mes: number): Observable<ArrendamientosDto> {
    return this.rest.request<void, ArrendamientosDto>({ method: 'GET', url: `${this.base}/arrendamientos/${organizacionId}`, params: { anio, mes } }, this.api);
  }

  /** El paquete para entregar: los cuatro estados con su comparativo y las notas, en PDF o Word. */
  paquete(organizacionId: string, anio: number, mes: number, formato: 'pdf' | 'word'): Observable<Blob> {
    return this.rest.request<void, Blob>(
      { method: 'GET', url: `${this.base}/paquete/${organizacionId}`, params: { anio, mes, formato }, responseType: 'blob' }, this.api);
  }

  /** Guarda lo que escribe el despacho en un punto «por completar» de las notas; vacío lo borra de ese ejercicio. */
  guardarTextoDeNota(organizacionId: string, entrada: { anio: number; clave: string; texto: string }): Observable<PendienteDeNotaDto> {
    return this.rest.request<typeof entrada, PendienteDeNotaDto>(
      { method: 'POST', url: `${this.base}/guardar-texto-de-nota/${organizacionId}`, body: entrada }, this.api);
  }

  guardarRentas(organizacionId: string, declaracion: DeclaracionDeRentasDto): Observable<DeclaracionDeRentasDto> {
    return this.rest.request<DeclaracionDeRentasDto, DeclaracionDeRentasDto>(
      { method: 'POST', url: `${this.base}/guardar-rentas/${organizacionId}`, body: declaracion }, this.api);
  }

  inventarios(organizacionId: string, anio: number, mes: number): Observable<InventariosDto> {
    return this.rest.request<void, InventariosDto>({ method: 'GET', url: `${this.base}/inventarios/${organizacionId}`, params: { anio, mes } }, this.api);
  }

  clientes(organizacionId: string, anio: number, mes: number): Observable<ClientesDto> {
    return this.rest.request<void, ClientesDto>({ method: 'GET', url: `${this.base}/clientes/${organizacionId}`, params: { anio, mes } }, this.api);
  }

  cliente(organizacionId: string, anio: number, mes: number, rfc: string): Observable<FichaDeClienteDto> {
    return this.rest.request<void, FichaDeClienteDto>({ method: 'GET', url: `${this.base}/cliente/${organizacionId}`, params: { anio, mes, rfc } }, this.api);
  }

  precios(organizacionId: string, anio: number, mes: number, rfc?: string | null, lado: 'compras' | 'ventas' = 'compras'): Observable<PreciosDto> {
    const params: Record<string, string | number> = { anio, mes, lado };
    if (rfc) {
      params['rfc'] = rfc;
    }
    return this.rest.request<void, PreciosDto>({ method: 'GET', url: `${this.base}/precios/${organizacionId}`, params }, this.api);
  }

  proveedor(organizacionId: string, anio: number, mes: number, rfc: string): Observable<FichaDeProveedorDto> {
    return this.rest.request<void, FichaDeProveedorDto>({ method: 'GET', url: `${this.base}/proveedor/${organizacionId}`, params: { anio, mes, rfc } }, this.api);
  }
}
