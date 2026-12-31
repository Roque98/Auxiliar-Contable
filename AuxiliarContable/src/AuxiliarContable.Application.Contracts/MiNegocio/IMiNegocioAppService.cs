using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AuxiliarContable.Concentrado;
using Volo.Abp.Application.Services;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// «Mi negocio» (pedido 29-nov-2026): el balance general vivo (Activo = Pasivo + Capital) que se abre en ramas hasta la
/// póliza y el CFDI, y la ficha de cada proveedor (qué se le compra, a crédito o de contado, en cuántos días se le paga,
/// antigüedad del saldo, peso en las compras y su situación en la lista 69-B). Sin IA: todo sale de las pólizas.
/// Lo ven el cliente y el despacho.
/// </summary>
public interface IMiNegocioAppService : IApplicationService
{
    Task<BalanceGeneralDto> GetBalanceAsync(Guid organizacionId, int anio, int mes);

    /// <summary>El estado de resultado integral (NIF B-3, por función) del mes y acumulado de enero al mes, con sus NIF y cuentas.</summary>
    Task<EstadoDeResultadosDto> GetResultadosAsync(Guid organizacionId, int anio, int mes);

    /// <summary>El estado de flujos de efectivo (NIF B-2): directo con sus pólizas y la conciliación del indirecto.</summary>
    Task<FlujosDeEfectivoDto> GetFlujosAsync(Guid organizacionId, int anio, int mes);

    /// <summary>El estado de cambios en el capital contable (NIF B-4), de enero (o de la apertura) al mes.</summary>
    Task<CambiosEnElCapitalDto> GetCapitalAsync(Guid organizacionId, int anio, int mes);

    /// <summary>
    /// El estado de actividades de una entidad con propósitos no lucrativos (NIF B-16): ingresos, costos y gastos y el cambio
    /// neto en cada tipo de patrimonio (no restringido, restringido temporal y permanentemente), con sus pólizas.
    /// </summary>
    Task<EstadoDeActividadesDto> GetActividadesAsync(Guid organizacionId, int anio, int mes);

    /// <summary>Qué cuentas son de patrimonio restringido y qué gastos son de programas (lo dice el despacho). Reemplaza lo anterior.</summary>
    Task<RestriccionesDelPatrimonioDto> GuardarRestriccionesAsync(Guid organizacionId, RestriccionesDelPatrimonioDto entrada);

    /// <summary>Las notas a los estados financieros, armadas con los cuatro estados y lo que falta completar.</summary>
    Task<NotasDto> GetNotasAsync(Guid organizacionId, int anio, int mes);

    /// <summary>
    /// Guarda lo que el despacho escribe en un punto «por completar» de las notas, para ese ejercicio (los que no cambian
    /// de un año a otro se arrastran a los siguientes). Texto vacío lo borra de ese ejercicio.
    /// </summary>
    Task<PendienteDeNotaDto> GuardarTextoDeNotaAsync(Guid organizacionId, TextoDeNotaDto entrada);

    /// <summary>
    /// Si es una entidad con fines no lucrativos (régimen 603, o lo dice en «Mi negocio»): entonces presenta situación
    /// financiera, actividades y flujos (NIF B-16); si no, situación financiera, resultado integral, cambios en el capital
    /// y flujos. La pantalla enseña solo los suyos.
    /// </summary>
    Task<TipoDeEntidadDto> GetTipoDeEntidadAsync(Guid organizacionId);

    /// <summary>
    /// El paquete para entregar en PDF o Word («pdf» o «word»): los cuatro estados financieros con su comparativo y las notas
    /// con lo que escribió el despacho; lo que falte sale marcado «por completar».
    /// </summary>
    Task<Volo.Abp.Content.IRemoteStreamContent> GetPaqueteAsync(Guid organizacionId, int anio, int mes, string formato);

    Task<ProveedoresDto> GetProveedoresAsync(Guid organizacionId, int anio, int mes);

    Task<FichaDeProveedorDto> GetProveedorAsync(Guid organizacionId, int anio, int mes, string rfc);

    /// <summary>
    /// El precio de cada producto comprado en los doce meses al cierre del mes (de los conceptos de los CFDI recibidos):
    /// por proveedor, en el tiempo y contra la referencia anónima de otros clientes del despacho. Con <paramref name="rfc"/>,
    /// solo los productos que se le compran a ese proveedor (comparados con los demás).
    /// </summary>
    /// <param name="lado">compras (lo que le compra a sus proveedores, por omisión) o ventas (lo que les vende a sus clientes).</param>
    Task<PreciosDto> GetPreciosAsync(Guid organizacionId, int anio, int mes, string? rfc, string? lado = null);

    Task<ClientesDto> GetClientesAsync(Guid organizacionId, int anio, int mes);

    /// <summary>Dice si un cliente es gobierno y de qué nivel (federal, estatal, municipal, paraestatal, publico), «no» si no lo es,
    /// o vacío para volver a lo que adivina el nombre. Manda sobre lo automático.</summary>
    Task<ClientesDto> MarcarGobiernoAsync(Guid organizacionId, int anio, int mes, MarcarGobiernoDto entrada);

    Task<FichaDeClienteDto> GetClienteAsync(Guid organizacionId, int anio, int mes, string rfc);

    /// <summary>
    /// El dinero del negocio: saldo de caja y bancos, entradas y salidas por mes, a dónde se va y de dónde viene, cuántos
    /// días alcanza, comisiones e intereses, lo que se debe a proveedores y lo que deben los clientes; y de la última
    /// conciliación, cada cuenta bancaria con su saldo y los movimientos que no tienen factura.
    /// </summary>
    Task<BancosDelNegocioDto> GetBancosAsync(Guid organizacionId, int anio, int mes);

    /// <summary>El mapa de riesgos del cliente: un semáforo con lo que miden Bancos, Proveedores y Clientes, rojo primero.</summary>
    Task<MapaDeRiesgosDto> GetRiesgosAsync(Guid organizacionId, int anio, int mes);

    /// <summary>
    /// El inventario: saldo de 115 por subcuenta (y la estimación de obsoletos 116), entradas, salidas y saldo por mes,
    /// costo de ventas y margen, rotación y días de inventario, el ciclo del dinero (inventario + cobro − pago) y, de los
    /// CFDI, los productos que compra y vende con su margen y los de lento movimiento.
    /// </summary>
    Task<InventariosDto> GetInventariosAsync(Guid organizacionId, int anio, int mes);

    /// <summary>
    /// Las rentas: cada arrendador con lo que se le paga al mes, cuánto subió, los meses sin renta registrada, las
    /// retenciones de ISR e IVA hechas contra las que tocan (persona moral que le paga a persona física), lo que se le
    /// debe, el depósito en garantía, su situación en la lista 69-B y sus pólizas.
    /// </summary>
    Task<ArrendamientosDto> GetArrendamientosAsync(Guid organizacionId, int anio, int mes);

    /// <summary>
    /// Lo que el negocio dice de sus rentas: sus arrendadores (con su local o sucursal y si son parte relacionada o
    /// familia), las cuentas contables donde registra la renta, o que no paga renta y por qué. Reemplaza lo anterior.
    /// </summary>
    Task<DeclaracionDeRentasDto> GuardarRentasAsync(Guid organizacionId, DeclaracionDeRentasDto entrada);

    Task<DeclaracionDeRentasDto> GetRentasDeclaradasAsync(Guid organizacionId);
}

/// <summary>Lo que el negocio dice de sus rentas (ver <see cref="IMiNegocioAppService.GuardarRentasAsync"/>).</summary>
public class DeclaracionDeRentasDto
{
    /// <summary>Por qué no paga renta: propio (el local es suyo), casa (el negocio está en su casa), prestado; null si paga.</summary>
    public string? SinRenta { get; set; }

    /// <summary>Lo que quiera aclarar, en sus palabras (máximo 500 caracteres).</summary>
    public string? Nota { get; set; }

    public List<ArrendadorDeclaradoDto> Arrendadores { get; set; } = [];

    /// <summary>Cuentas contables donde registra la renta (p. ej. 603.99), además de las de arrendamiento.</summary>
    public List<string> Cuentas { get; set; } = [];
}

public class ArrendadorDeclaradoDto
{
    public string Rfc { get; set; } = "";
    public string? Nombre { get; set; }

    /// <summary>El local o la sucursal que le renta (matriz, sucursal centro, bodega…).</summary>
    public string? Local { get; set; }

    /// <summary>familiar, socio (participa en la administración, el control o el capital), grupo (empresa del mismo grupo); null si ninguno.</summary>
    public string? Relacion { get; set; }
}

public class ArrendamientosDto
{
    public int Anio { get; set; }
    public int Mes { get; set; }
    public bool HayContabilidad { get; set; }

    /// <summary>El RFC del negocio es de persona moral (12 caracteres): retiene ISR e IVA a arrendadores personas físicas.</summary>
    public bool EsPersonaMoral { get; set; }

    public decimal RentaDelAnio { get; set; }

    /// <summary>La suma de la renta vigente de cada arrendador.</summary>
    public decimal RentaMensual { get; set; }

    public List<ArrendadorDto> Arrendadores { get; set; } = [];

    /// <summary>La renta vigente por local o sucursal (de lo declarado); vacío si no dijo locales.</summary>
    public List<RentaDelLocalDto> Locales { get; set; } = [];

    public DeclaracionDeRentasDto Declaracion { get; set; } = new();
    public ListaSatDto Lista69B { get; set; } = new();
    public List<string> Avisos { get; set; } = [];
}

public class RentaDelLocalDto
{
    public string Local { get; set; } = "";
    public decimal RentaMensual { get; set; }
    public int Arrendadores { get; set; }
}

public class ArrendadorDto
{
    public string Rfc { get; set; } = "";
    public string Nombre { get; set; } = "";
    public bool PersonaFisica { get; set; }

    /// <summary>El negocio dijo que es su arrendador.</summary>
    public bool Declarado { get; set; }

    public string? Local { get; set; }
    public string? Relacion { get; set; }

    /// <summary>Socio o empresa del grupo: parte relacionada (art. 179 LISR).</summary>
    public bool ParteRelacionada { get; set; }
    public decimal RentaDelAnio { get; set; }

    /// <summary>Lo del año cargado a costo (5xx, el local se usa para producir o dar el servicio) y a gasto (6xx).</summary>
    public decimal EnCosto { get; set; }

    public decimal EnGasto { get; set; }
    public decimal RentaVigente { get; set; }

    /// <summary>El mes (AAAA-MM) de la última renta registrada.</summary>
    public string UltimoMes { get; set; } = "";

    /// <summary>Cuánto subió la renta en los doce meses, en %.</summary>
    public decimal? Aumento { get; set; }

    public List<string> MesesSinRenta { get; set; } = [];
    public decimal IvaDelAnio { get; set; }
    public decimal RetencionIsr { get; set; }
    public decimal RetencionIva { get; set; }
    public decimal RetencionIsrEsperada { get; set; }
    public decimal RetencionIvaEsperada { get; set; }

    /// <summary>La retención de ISR corresponde a RESICO (1.25 %).</summary>
    public bool Resico { get; set; }

    public decimal Saldo { get; set; }
    public decimal Deposito { get; set; }
    public decimal PagadoEnElAnio { get; set; }
    public string? Situacion69B { get; set; }
    public string? Nivel69B { get; set; }
    public List<RentaDelMesDto> PorMes { get; set; } = [];
    public List<OperacionConProveedorDto> Operaciones { get; set; } = [];
    public List<string> Avisos { get; set; } = [];
}

public class RentaDelMesDto
{
    public string Periodo { get; set; } = "";
    public decimal Renta { get; set; }
}

public class InventariosDto
{
    public int Anio { get; set; }
    public int Mes { get; set; }
    public bool HayContabilidad { get; set; }

    /// <summary>Hay cuenta de inventarios (115) con saldo o movimientos.</summary>
    public bool HayInventario { get; set; }

    public decimal Saldo { get; set; }

    /// <summary>Estimación de inventarios obsoletos y de lento movimiento (116), en positivo.</summary>
    public decimal Estimacion { get; set; }

    public decimal SaldoNeto { get; set; }
    public List<SaldoDeCuentaDto> Cuentas { get; set; } = [];
    public List<InventarioDelMesDto> PorMes { get; set; } = [];
    public decimal CostoDeVentasDelAnio { get; set; }
    public decimal VentasDelAnio { get; set; }

    /// <summary>(Ventas − costo de ventas) / ventas del año, en %.</summary>
    public decimal? MargenBruto { get; set; }

    public decimal InventarioPromedio { get; set; }

    /// <summary>Cuántas veces al año se vende el inventario promedio.</summary>
    public decimal? Rotacion { get; set; }

    public int? DiasDeInventario { get; set; }
    public int? DiasDeCobro { get; set; }
    public int? DiasDePago { get; set; }

    /// <summary>Días de inventario + días de cobro − días de pago: cuánto tarda en regresar el dinero que se pone en mercancía.</summary>
    public int? CicloDelDinero { get; set; }

    /// <summary>Hay conceptos de CFDI (compras o ventas) en los doce meses.</summary>
    public bool HayRenglones { get; set; }

    public List<ProductoDeInventarioDto> Productos { get; set; } = [];
    public bool ProductosRecortados { get; set; }
    public int LentoMovimiento { get; set; }
    public decimal ValorLentoMovimiento { get; set; }
    public int DiasDeLentoMovimiento { get; set; }
    public List<string> Avisos { get; set; } = [];
}

public class InventarioDelMesDto
{
    public string Periodo { get; set; } = "";
    public decimal Entradas { get; set; }
    public decimal Salidas { get; set; }
    public decimal Saldo { get; set; }
    public decimal CostoDeVentas { get; set; }
    public decimal Ventas { get; set; }
}

public class ProductoDeInventarioDto
{
    public string Clave { get; set; } = "";
    public string ClaveUnidad { get; set; } = "";
    public string Unidad { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public decimal Comprado { get; set; }
    public decimal CostoPromedio { get; set; }
    public decimal Vendido { get; set; }
    public decimal PrecioPromedio { get; set; }
    public decimal? Margen { get; set; }

    /// <summary>Comprado − vendido en los doce meses (sin el inventario inicial): una estimación.</summary>
    public decimal Existencia { get; set; }

    public decimal ValorDeExistencia { get; set; }
    public string UltimaCompra { get; set; } = "";
    public string? UltimaVenta { get; set; }
    public int DiasSinVender { get; set; }
    public bool LentoMovimiento { get; set; }
}

public class BancosDelNegocioDto
{
    public int Anio { get; set; }
    public int Mes { get; set; }
    public bool HayContabilidad { get; set; }

    /// <summary>Caja (101) más bancos (102) al cierre del mes, de la contabilidad.</summary>
    public decimal Saldo { get; set; }

    public decimal SaldoCaja { get; set; }
    public decimal SaldoBancos { get; set; }

    /// <summary>Salida promedio por día de los últimos tres meses.</summary>
    public decimal GastoDiario { get; set; }

    /// <summary>Cuántos días de salidas cubre el saldo; null si no hay salidas.</summary>
    public int? DiasDeEfectivo { get; set; }

    public decimal Comisiones { get; set; }
    public decimal Intereses { get; set; }

    /// <summary>Lo que se debe a proveedores y cuánto de eso tiene más de 60 días.</summary>
    public decimal PorPagar { get; set; }
    public decimal PorPagarVencido { get; set; }

    /// <summary>Lo que deben los clientes y cuánto de eso tiene más de 60 días.</summary>
    public decimal PorCobrar { get; set; }
    public decimal PorCobrarVencido { get; set; }

    public List<FlujoDelMesDto> PorMes { get; set; } = [];
    public List<ConceptoDeFlujoDto> Salidas { get; set; } = [];
    public List<ConceptoDeFlujoDto> Entradas { get; set; } = [];

    /// <summary>El mes de la última conciliación con estados de cuenta (AAAA-MM), hasta el mes pedido.</summary>
    public string? MesConciliado { get; set; }

    public DateTime? ConciliadaUtc { get; set; }
    public List<CuentaBancariaDto> Cuentas { get; set; } = [];
    public List<MovimientoSinFacturaDto> SinFactura { get; set; } = [];

    /// <summary>Compras y ventas en otra moneda de los últimos doce meses (de los CFDI); null si todo es en pesos.</summary>
    public MonedaExtranjeraDto? MonedaExtranjera { get; set; }

    /// <summary>Seguros pagados en los últimos doce meses (de la clave SAT de los CFDI recibidos), por ramo y aseguradora.</summary>
    public List<SeguroPagadoDto> Seguros { get; set; } = [];

    /// <summary>El dinero de las próximas 13 semanas al ritmo de los últimos tres meses; null sin movimientos.</summary>
    public ProyeccionDeEfectivoDto? Proyeccion { get; set; }

    /// <summary>Lo que deja la operación al mes, para medir cuánto pago de crédito aguanta el negocio.</summary>
    public CapacidadDeCreditoDto? Capacidad { get; set; }

    public List<string> Avisos { get; set; } = [];
}

/// <summary>Proyección de 13 semanas: saldo de caja y bancos más el ritmo semanal de entradas y salidas de los últimos tres meses.</summary>
public class ProyeccionDeEfectivoDto
{
    public decimal EntradaSemanal { get; set; }
    public decimal SalidaSemanal { get; set; }

    /// <summary>Entrada semanal si el cliente principal compra la mitad.</summary>
    public decimal EntradaSemanalPresion { get; set; }

    /// <summary>% de las ventas del año del cliente principal (sin el público en general).</summary>
    public decimal PrincipalPorcentaje { get; set; }

    public string PrincipalNombre { get; set; } = "";
    public List<SemanaProyectadaDto> Semanas { get; set; } = [];

    /// <summary>Primer día (AAAA-MM-DD) de la semana en que el saldo quedaría negativo; null si alcanza las 13.</summary>
    public string? EnRojoNormal { get; set; }

    public string? EnRojoPresion { get; set; }
}

public class SemanaProyectadaDto
{
    public string Inicio { get; set; } = "";
    public decimal Normal { get; set; }
    public decimal Presion { get; set; }
}

/// <summary>Base para medir la capacidad de pago (DSCR = lo que deja la operación ÷ lo que se paga de créditos).</summary>
public class CapacidadDeCreditoDto
{
    /// <summary>Utilidad de operación promedio al mes del año (sin sumar la depreciación: es conservador).</summary>
    public decimal UtilidadDeOperacionMensual { get; set; }

    public int Meses { get; set; }

    /// <summary>Cobertura mínima de referencia (método; se puede cambiar en pantalla).</summary>
    public decimal DscrMinimo { get; set; } = 1.25m;

    /// <summary>El pago mensual de créditos que deja esa cobertura (antes de restar lo que ya se paga).</summary>
    public decimal PagoMaximo { get; set; }
}

public class MapaDeRiesgosDto
{
    public int Anio { get; set; }
    public int Mes { get; set; }
    public List<RiesgoDto> Riesgos { get; set; } = [];
}

public class RiesgoDto
{
    /// <summary>F1…F5 (financieros), C1-C2 (cobranza y pagos), N… (no financieros).</summary>
    public string Clave { get; set; } = "";

    public string Nombre { get; set; } = "";

    /// <summary>rojo, ambar, verde o sin_datos.</summary>
    public string Nivel { get; set; } = "";

    public string Senal { get; set; } = "";
    public string QueHacer { get; set; } = "";

    /// <summary>La pestaña de «Mi negocio» donde se ve el detalle.</summary>
    public string Pestana { get; set; } = "";
}

public class SeguroPagadoDto
{
    public string Ramo { get; set; } = "";
    public string Aseguradora { get; set; } = "";

    /// <summary>Lo pagado en el año, sin IVA.</summary>
    public decimal Pagado { get; set; }

    public int Facturas { get; set; }
    public string UltimoPago { get; set; } = "";
}

public class MonedaExtranjeraDto
{
    public string Desde { get; set; } = "";
    public string Hasta { get; set; } = "";
    public decimal ComprasPesos { get; set; }
    public decimal VentasPesos { get; set; }

    /// <summary>% de las compras (en pesos) que fueron en otra moneda.</summary>
    public decimal PorcentajeDeCompras { get; set; }

    public decimal PorcentajeDeVentas { get; set; }
    public List<ExposicionPorMonedaDto> Monedas { get; set; } = [];
}

public class ExposicionPorMonedaDto
{
    public string Moneda { get; set; } = "";
    public decimal ComprasOriginal { get; set; }
    public decimal VentasOriginal { get; set; }
    public decimal ComprasPesos { get; set; }
    public decimal VentasPesos { get; set; }
    public decimal TipoDeCambioPromedio { get; set; }

    /// <summary>Ventas − compras en la moneda: negativo, una subida de esa moneda le encarece; positivo, le favorece.</summary>
    public decimal Posicion { get; set; }

    /// <summary>Pesos que cambiaría el margen si esa moneda sube 10 % (negativo: pierde).</summary>
    public decimal Sensibilidad { get; set; }
}

public class FlujoDelMesDto
{
    public string Periodo { get; set; } = "";
    public decimal Entradas { get; set; }
    public decimal Salidas { get; set; }
    public decimal Saldo { get; set; }
}

public class ConceptoDeFlujoDto
{
    public string Concepto { get; set; } = "";
    public decimal Importe { get; set; }
    public decimal Porcentaje { get; set; }
}

public class CuentaBancariaDto
{
    public string Banco { get; set; } = "";

    /// <summary>Solo los últimos cuatro dígitos («••1234»).</summary>
    public string Cuenta { get; set; } = "";

    public string Tipo { get; set; } = "";
    public string? Periodo { get; set; }
    public decimal? SaldoFinal { get; set; }

    /// <summary>Si lo leído cuadra con los totales que imprime el banco.</summary>
    public bool Cuadra { get; set; }

    public int Movimientos { get; set; }
    public int Conciliados { get; set; }
    public int SinFactura { get; set; }
    public decimal ImporteSinFactura { get; set; }

    // Cómo usa la cuenta (para comparar productos bancarios con sus números reales)
    public decimal? SaldoPromedio { get; set; }
    public int Depositos { get; set; }
    public int Cargos { get; set; }
    public int DepositosEnEfectivo { get; set; }
}

public class MovimientoSinFacturaDto
{
    public string? Fecha { get; set; }
    public string Banco { get; set; } = "";
    public string Concepto { get; set; } = "";
    public string Contraparte { get; set; } = "";
    public decimal Importe { get; set; }

    /// <summary>true: entró dinero (depósito); false: salió (pago, retiro).</summary>
    public bool Entrada { get; set; }
}

public class ClientesDto
{
    public int Anio { get; set; }
    public int Mes { get; set; }
    public bool HayContabilidad { get; set; }

    /// <summary>Ventas sin IVA de enero al mes, a todos los clientes.</summary>
    public decimal VentasDelAnio { get; set; }

    /// <summary>Lo que le deben al cierre del mes (cuenta 105).</summary>
    public decimal SaldoTotal { get; set; }

    /// <summary>Lo que le deben con más de 90 días.</summary>
    public decimal Vencido { get; set; }

    public List<ClienteResumenDto> Clientes { get; set; } = [];
    public DependenciaDto? Dependencia { get; set; }
    public ListaSatDto Lista69B { get; set; } = new();

    /// <summary>Ventas facturadas sin inflación (INPC de Banxico): últimos doce meses contra los doce anteriores.</summary>
    public VentasRealesDto? VentasReales { get; set; }

    /// <summary>Ventas a gobierno y cuánto tarda en pagar contra el plazo de ley; null si no le vende a gobierno.</summary>
    public VentasAGobiernoDto? Gobierno { get; set; }

    public List<string> Avisos { get; set; } = [];
}

public class MarcarGobiernoDto
{
    public string Rfc { get; set; } = "";

    /// <summary>federal, estatal, municipal, paraestatal, publico, no; vacío = lo automático.</summary>
    public string? Nivel { get; set; }
}

public class VentasAGobiernoDto
{
    public decimal Ventas { get; set; }

    /// <summary>% de las ventas del año.</summary>
    public decimal Porcentaje { get; set; }

    /// <summary>% de las ventas del año por nivel (federal, estatal, municipal, paraestatal, publico).</summary>
    public Dictionary<string, decimal> PorNivel { get; set; } = [];

    public decimal Saldo { get; set; }

    /// <summary>Lo que debe gobierno con más de 90 días.</summary>
    public decimal Vencido { get; set; }

    /// <summary>Días promedio reales de cobro (ponderado por ventas).</summary>
    public int? DiasPromedio { get; set; }

    /// <summary>Plazo de referencia de la ley en días naturales: 24 (adquisiciones, LAASSP 73) o 20 (obra, LOPSRM 54).</summary>
    public int PlazoDeLey { get; set; }

    public string FundamentoDelPlazo { get; set; } = "";
    public List<ClienteDeGobiernoDto> Clientes { get; set; } = [];
}

public class ClienteDeGobiernoDto
{
    public string Rfc { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Nivel { get; set; } = "";

    /// <summary>Lo dijo el despacho o el cliente (si no, salió del nombre).</summary>
    public bool Declarado { get; set; }

    public decimal Ventas { get; set; }
    public decimal Porcentaje { get; set; }
    public decimal Saldo { get; set; }
    public decimal Vencido { get; set; }
    public int? DiasDeCobro { get; set; }

    /// <summary>Días de más contra el plazo de ley (negativo: paga antes).</summary>
    public int? DiasDeMas { get; set; }
}

public class VentasRealesDto
{
    /// <summary>creciendo, estancado, cayendo; o sin_indice (falta el INPC) o sin_datos (faltan meses).</summary>
    public string Estado { get; set; } = "";

    public string? Nota { get; set; }
    public decimal UltimosDoceNominal { get; set; }
    public decimal AnterioresDoceNominal { get; set; }
    public decimal CrecimientoNominal { get; set; }

    /// <summary>En pesos del último INPC publicado.</summary>
    public decimal UltimosDoceReal { get; set; }

    public decimal AnterioresDoceReal { get; set; }
    public decimal CrecimientoReal { get; set; }

    /// <summary>Inflación promedio de los últimos doce meses contra los doce anteriores, en %.</summary>
    public decimal Inflacion { get; set; }

    /// <summary>El mes (AAAA-MM) del INPC con que se expresan los pesos.</summary>
    public string MesDelIndice { get; set; } = "";

    public List<VentaRealDelMesDto> Meses { get; set; } = [];
}

public class VentaRealDelMesDto
{
    public string Periodo { get; set; } = "";
    public decimal Nominal { get; set; }
    public decimal Real { get; set; }
}

public class GastoRecurrenteDto
{
    public string Rfc { get; set; } = "";
    public string Nombre { get; set; } = "";

    /// <summary>Concepto con más importe en sus facturas (la descripción del CFDI).</summary>
    public string Concepto { get; set; } = "";

    /// <summary>Meses con un importe parecido al típico.</summary>
    public int Meses { get; set; }

    /// <summary>Importe típico al mes (mediana), en pesos y sin impuestos.</summary>
    public decimal ImporteTipico { get; set; }

    /// <summary>Lo facturado por ese proveedor en los doce meses.</summary>
    public decimal TotalDelPeriodo { get; set; }

    public string PrimerMes { get; set; } = "";
    public string UltimoMes { get; set; } = "";
}

public class PosibleDuplicadoDto
{
    public string Rfc { get; set; } = "";
    public string Nombre { get; set; } = "";

    /// <summary>Subtotal en pesos (sin impuestos) de cada una.</summary>
    public decimal Importe { get; set; }

    public string Fecha1 { get; set; } = "";
    public string Uuid1 { get; set; } = "";
    public string Fecha2 { get; set; } = "";
    public string Uuid2 { get; set; } = "";
}

/// <summary>Qué tanto depende el negocio de pocos clientes o proveedores (sin el público en general).</summary>
public class DependenciaDto
{
    /// <summary>Índice Herfindahl-Hirschman, de 0 a 10,000.</summary>
    public decimal Hhi { get; set; }

    /// <summary>baja (hasta 1,500), moderada (hasta 2,500) o alta.</summary>
    public string Nivel { get; set; } = "";

    /// <summary>Cuántos del mismo tamaño darían la misma dependencia (10,000 / HHI).</summary>
    public decimal Equivale { get; set; }

    /// <summary>% del importe del principal.</summary>
    public decimal Principal { get; set; }

    public string PrincipalNombre { get; set; } = "";

    /// <summary>% del importe de los cinco principales.</summary>
    public decimal Cinco { get; set; }

    public int Cuantos { get; set; }

    /// <summary>Cuántos son A (el primer 80 %), B (hasta el 95 %) y C (el resto).</summary>
    public int ClaseA { get; set; }
    public int ClaseB { get; set; }
    public int ClaseC { get; set; }

    /// <summary>% de las ventas al público en general (solo clientes).</summary>
    public decimal PublicoEnGeneral { get; set; }
}

public class ClienteResumenDto
{
    public string Rfc { get; set; } = "";
    public string Nombre { get; set; } = "";
    public decimal VentasDelAnio { get; set; }

    /// <summary>Lo que debe al cierre del mes (negativo: saldo a su favor o anticipo).</summary>
    public decimal Saldo { get; set; }

    /// <summary>% de las ventas del año que fueron a él.</summary>
    public decimal Concentracion { get; set; }

    public int? DiasPromedioDeCobro { get; set; }
    public decimal PorcentajeACredito { get; set; }

    /// <summary>Lo que debe con más de 90 días.</summary>
    public decimal Vencido { get; set; }

    public bool PublicoEnGeneral { get; set; }

    /// <summary>Nivel de gobierno (federal, estatal, municipal, paraestatal, publico) si es ente público; null si no.</summary>
    public string? Gobierno { get; set; }

    /// <summary>A, B o C (Pareto de las ventas del año); vacío para el público en general.</summary>
    public string Clase { get; set; } = "";

    public string? Situacion69B { get; set; }
    public string? Nivel69B { get; set; }
}

public class FichaDeClienteDto : ClienteResumenDto
{
    public int Anio { get; set; }
    public int Mes { get; set; }
    public int Lugar { get; set; }
    public int DeCuantos { get; set; }
    public decimal VentasACredito { get; set; }
    public decimal VentasDeContado { get; set; }
    public decimal CobradoEnElAnio { get; set; }
    public string? Explicacion69B { get; set; }
    public List<TramoDeAntiguedadDto> Antiguedad { get; set; } = [];

    /// <summary>Por mes: Compras = ventas, Pagos = cobros (mismo DTO que el de proveedores).</summary>
    public List<ComprasDelMesDto> PorMes { get; set; } = [];

    public List<OperacionConProveedorDto> Operaciones { get; set; } = [];
    public bool OperacionesRecortadas { get; set; }
    public ListaSatDto Lista69B { get; set; } = new();
    public List<string> Avisos { get; set; } = [];
}

public class PreciosDto
{
    public int Anio { get; set; }
    public int Mes { get; set; }
    public string Desde { get; set; } = "";
    public string Hasta { get; set; } = "";
    public string? Rfc { get; set; }

    /// <summary>compras o ventas.</summary>
    public string Lado { get; set; } = "compras";

    /// <summary>Si hay conceptos de facturas recibidas en el periodo (sin ellos no hay precios que comparar).</summary>
    public bool HayRenglones { get; set; }

    /// <summary>Lo que se habría ahorrado comprando cada producto al mejor precio que ya se consiguió con otro proveedor.</summary>
    public decimal AhorroPosible { get; set; }

    /// <summary>Cuántos clientes distintos hacen falta para dar la referencia anónima.</summary>
    public int MinimoDeClientes { get; set; }

    public List<ProductoCompradoDto> Productos { get; set; } = [];
    public bool ProductosRecortados { get; set; }
    public List<string> Avisos { get; set; } = [];
}

public class ProductoCompradoDto
{
    public string Clave { get; set; } = "";
    public string ClaveUnidad { get; set; } = "";
    public string Unidad { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public decimal Cantidad { get; set; }
    public decimal Total { get; set; }

    /// <summary>Precio unitario promedio (ponderado por cantidad), sin IVA y con descuentos.</summary>
    public decimal Promedio { get; set; }
    public decimal Minimo { get; set; }
    public decimal Maximo { get; set; }
    public decimal Primero { get; set; }
    public decimal Ultimo { get; set; }
    public string PrimeraFecha { get; set; } = "";
    public string UltimaFecha { get; set; } = "";

    /// <summary>% del primer al último precio del periodo.</summary>
    public decimal Variacion { get; set; }

    public decimal AhorroPosible { get; set; }
    public List<PrecioDeProveedorDto> Proveedores { get; set; } = [];
    public ReferenciaDePrecioDto? Referencia { get; set; }
}

public class PrecioDeProveedorDto
{
    public string Rfc { get; set; } = "";
    public string Nombre { get; set; } = "";
    public decimal Cantidad { get; set; }
    public decimal Total { get; set; }
    public decimal Promedio { get; set; }
    public decimal Ultimo { get; set; }
    public string UltimaFecha { get; set; } = "";
    public bool ElMejor { get; set; }
}

/// <summary>Lo que pagan otros clientes del despacho por el mismo producto: solo números, nunca quiénes.</summary>
public class ReferenciaDePrecioDto
{
    public int Clientes { get; set; }
    public decimal Mediana { get; set; }
    public decimal P25 { get; set; }
    public decimal P75 { get; set; }

    /// <summary>arriba (más caro que 3 de cada 4), en_rango o abajo.</summary>
    public string Comparacion { get; set; } = "";
}

public class BalanceGeneralDto
{
    public int Anio { get; set; }
    public int Mes { get; set; }
    public bool HayContabilidad { get; set; }
    public string Desde { get; set; } = "";
    public int MesesConPolizas { get; set; }
    public DateTime? UltimaContabilizacionUtc { get; set; }
    public decimal Activo { get; set; }
    public decimal Pasivo { get; set; }
    public decimal Capital { get; set; }

    /// <summary>Activo − (Pasivo + Capital): cero si todo cuadra.</summary>
    public decimal Diferencia { get; set; }

    /// <summary>Si hay periodo anterior para comparar (NIF A-1, capítulo 80; NIF B-9 a fechas intermedias).</summary>
    public bool HayAnterior { get; set; }

    /// <summary>Con qué se compara: «31/12/2025», «los saldos de apertura» o «enero a junio de 2025».</summary>
    public string Anterior { get; set; } = "";

    public decimal? ActivoAnterior { get; set; }
    public decimal? PasivoAnterior { get; set; }
    public decimal? CapitalAnterior { get; set; }

    public List<SeccionDelBalanceDto> Secciones { get; set; } = [];

    /// <summary>De dónde salen los números y nombres de las cuentas: «propio» (el catálogo que subió) o «sat» (código agrupador).</summary>
    public string Catalogo { get; set; } = "sat";

    /// <summary>El archivo del catálogo propio, si lo hay.</summary>
    public string? CatalogoArchivo { get; set; }

    /// <summary>Las NIF de la serie E (y su estructura) que le tocan por su actividad o régimen.</summary>
    public List<string> PorActividad { get; set; } = [];

    /// <summary>La ficha de cada NIF que aparece en el balance (por clave: C-3, D-1…), incluida la serie A como «A».</summary>
    public Dictionary<string, FichaNifDto> Fichas { get; set; } = [];

    public List<string> Avisos { get; set; } = [];
}

/// <summary>El estado de resultado integral con la estructura de la NIF B-3 (clasificación por función).</summary>
public class EstadoDeResultadosDto
{
    public int Anio { get; set; }
    public int Mes { get; set; }
    public bool HayContabilidad { get; set; }
    public int MesesConPolizas { get; set; }

    /// <summary>Renglones y niveles de utilidad en orden: ventas, costo, utilidad bruta, gastos… resultado integral.</summary>
    public List<RenglonDeResultadosDto> Renglones { get; set; } = [];

    public decimal VentasNetas { get; set; }
    public decimal UtilidadBruta { get; set; }
    public decimal UtilidadDeOperacion { get; set; }
    public decimal UtilidadAntesDeImpuestos { get; set; }

    /// <summary>Acumulada de enero al mes; es el «resultado del ejercicio» del capital en el balance.</summary>
    public decimal UtilidadNeta { get; set; }

    public decimal UtilidadNetaDelMes { get; set; }

    /// <summary>Utilidad neta entre ventas netas, en % (null sin ventas).</summary>
    public decimal? MargenNeto { get; set; }

    /// <summary>Si hay periodo anterior para comparar (NIF A-1, capítulo 80; NIF B-9 a fechas intermedias).</summary>
    public bool HayAnterior { get; set; }

    /// <summary>Con qué se compara: «31/12/2025», «los saldos de apertura» o «enero a junio de 2025».</summary>
    public string Anterior { get; set; } = "";

    public decimal? VentasNetasAnterior { get; set; }
    public decimal? UtilidadNetaAnterior { get; set; }

    public string Catalogo { get; set; } = "sat";
    public string? CatalogoArchivo { get; set; }
    public List<string> PorActividad { get; set; } = [];
    public Dictionary<string, FichaNifDto> Fichas { get; set; } = [];
    public List<string> Avisos { get; set; } = [];
}

/// <summary>Un renglón del estado de resultados (con sus NIF, rubros y cuentas) o un nivel de utilidad.</summary>
public class RenglonDeResultadosDto
{
    /// <summary>ingresos, costo, gastos, otros, rif, participacion, impuestos; o bruta, operacion, antes, neta, integral (niveles).</summary>
    public string Clave { get; set; } = "";

    public string Nombre { get; set; } = "";
    public string Explicacion { get; set; } = "";

    /// <summary>Es un nivel de utilidad (subtotal), no un renglón con cuentas.</summary>
    public bool Nivel { get; set; }

    /// <summary>Se resta (costo o gasto, en sentido deudor); si no, suma (ingreso o neto, positivo si es a favor).</summary>
    public bool Resta { get; set; }

    public decimal DelMes { get; set; }
    public decimal Acumulado { get; set; }

    /// <summary>Lo acumulado del mismo periodo del año anterior.</summary>
    public decimal? AcumuladoAnterior { get; set; }

    /// <summary>Lo acumulado entre las ventas netas acumuladas, en % (null sin ventas).</summary>
    public decimal? PorcentajeDeVentas { get; set; }

    /// <summary>Las NIF del renglón con sus rubros y cuentas (importes acumulados en el sentido del renglón).</summary>
    public List<NormaDelBalanceDto> Normas { get; set; } = [];
}

/// <summary>El estado de flujos de efectivo (NIF B-2), de enero (o de la apertura) al mes.</summary>
public class FlujosDeEfectivoDto
{
    public int Anio { get; set; }
    public int Mes { get; set; }
    public bool HayContabilidad { get; set; }

    /// <summary>Desde qué mes va el periodo (AAAA-MM): enero, o el de los saldos de apertura si es después.</summary>
    public string Desde { get; set; } = "";

    public decimal EfectivoAlInicio { get; set; }
    public decimal Operacion { get; set; }
    public decimal Inversion { get; set; }

    /// <summary>Operación + inversión: efectivo excedente para financiamiento (o, si es negativo, a obtener de él).</summary>
    public decimal Excedente { get; set; }

    public decimal Financiamiento { get; set; }
    public decimal IncrementoNeto { get; set; }
    public decimal EfectivoAlFinal { get; set; }
    public decimal IncrementoDelMes { get; set; }

    /// <summary>Si hay periodo anterior para comparar (NIF A-1, capítulo 80; NIF B-9 a fechas intermedias).</summary>
    public bool HayAnterior { get; set; }

    /// <summary>Con qué se compara: «31/12/2025», «los saldos de apertura» o «enero a junio de 2025».</summary>
    public string Anterior { get; set; } = "";

    public decimal? EfectivoAlInicioAnterior { get; set; }
    public decimal? ExcedenteAnterior { get; set; }
    public decimal? IncrementoNetoAnterior { get; set; }
    public decimal? EfectivoAlFinalAnterior { get; set; }

    /// <summary>Operación, inversión y financiamiento, con sus conceptos (método directo).</summary>
    public List<ActividadDeFlujoDto> Actividades { get; set; } = [];

    /// <summary>La operación por el método indirecto; su suma es la operación del directo.</summary>
    public List<RenglonDeFlujoDto> Indirecto { get; set; } = [];

    public Dictionary<string, FichaNifDto> Fichas { get; set; } = [];
    public List<string> Avisos { get; set; } = [];
}

public class ActividadDeFlujoDto
{
    /// <summary>operacion, inversion o financiamiento.</summary>
    public string Clave { get; set; } = "";

    public string Nombre { get; set; } = "";
    public string Explicacion { get; set; } = "";
    public decimal Total { get; set; }
    public decimal DelMes { get; set; }
    public decimal? TotalAnterior { get; set; }
    public List<ConceptoDelEstadoDeFlujosDto> Conceptos { get; set; } = [];
}

public class ConceptoDelEstadoDeFlujosDto
{
    public string Nombre { get; set; } = "";

    /// <summary>Positivo si entró efectivo, negativo si salió.</summary>
    public decimal Importe { get; set; }

    public decimal DelMes { get; set; }
    public decimal? ImporteAnterior { get; set; }

    /// <summary>Las pólizas que lo forman, las más recientes primero (hasta 30).</summary>
    public List<PolizaDeFlujoDto> Polizas { get; set; } = [];

    public int TotalDePolizas { get; set; }
}

public class PolizaDeFlujoDto
{
    public string Fecha { get; set; } = "";

    /// <summary>«Egresos 12».</summary>
    public string Poliza { get; set; } = "";

    public string Concepto { get; set; } = "";
    public decimal Importe { get; set; }
}

public class RenglonDeFlujoDto
{
    public string Nombre { get; set; } = "";
    public decimal Importe { get; set; }
}

/// <summary>El estado de cambios en el capital contable (NIF B-4): de los saldos iniciales a los finales de cada rubro.</summary>
public class CambiosEnElCapitalDto
{
    public int Anio { get; set; }
    public int Mes { get; set; }
    public bool HayContabilidad { get; set; }

    /// <summary>Desde qué mes va el periodo (AAAA-MM): enero, o el de los saldos de apertura si es después.</summary>
    public string Desde { get; set; } = "";

    /// <summary>Los rubros del capital que tienen saldo o movimiento (columnas del estado).</summary>
    public List<ColumnaDeCapitalDto> Columnas { get; set; } = [];

    /// <summary>Saldos iniciales, ajustes, movimientos de propietarios, de reservas, resultado integral y saldos finales.</summary>
    public List<RenglonDeCapitalDto> Renglones { get; set; } = [];

    public decimal CapitalAlInicio { get; set; }
    public decimal MovimientosDePropietarios { get; set; }
    public decimal ResultadoIntegral { get; set; }
    public decimal CapitalAlFinal { get; set; }

    /// <summary>El capital del balance al mes: los saldos finales deben ser lo mismo.</summary>
    public decimal CapitalDelBalance { get; set; }

    /// <summary>Si hay periodo anterior para comparar (NIF A-1, capítulo 80; NIF B-9 a fechas intermedias).</summary>
    public bool HayAnterior { get; set; }

    /// <summary>Con qué se compara: «31/12/2025», «los saldos de apertura» o «enero a junio de 2025».</summary>
    public string Anterior { get; set; } = "";

    public Dictionary<string, FichaNifDto> Fichas { get; set; } = [];
    public List<string> Avisos { get; set; } = [];
}

public class ColumnaDeCapitalDto
{
    public string Clave { get; set; } = "";
    public string Nombre { get; set; } = "";

    /// <summary>Capital contribuido o capital ganado (NIF B-4, párrafo 51.4).</summary>
    public string Grupo { get; set; } = "";

    public string Explicacion { get; set; } = "";
}

public class RenglonDeCapitalDto
{
    public string Clave { get; set; } = "";
    public string Nombre { get; set; } = "";

    /// <summary>saldo, ajustes, propietarios, reservas o integral.</summary>
    public string Seccion { get; set; } = "";

    public string Explicacion { get; set; } = "";

    /// <summary>Saldos y subtotales (se resaltan).</summary>
    public bool Nivel { get; set; }

    /// <summary>Un importe por columna, en el orden de <see cref="CambiosEnElCapitalDto.Columnas"/>; positivo aumenta el capital.</summary>
    public List<decimal> Importes { get; set; } = [];

    public decimal Total { get; set; }

    /// <summary>El total del mismo renglón en el periodo anterior.</summary>
    public decimal? TotalAnterior { get; set; }

    /// <summary>Las pólizas que lo forman, las más recientes primero (hasta 30).</summary>
    public List<PolizaDeFlujoDto> Polizas { get; set; } = [];

    public int TotalDePolizas { get; set; }
}

/// <summary>El estado de actividades (NIF B-16, párrafos 52.4 a 52.20).</summary>
public class EstadoDeActividadesDto
{
    public int Anio { get; set; }
    public int Mes { get; set; }
    public bool HayContabilidad { get; set; }

    /// <summary>De qué mes parte («2026-01», o el de la apertura si es de después).</summary>
    public string Desde { get; set; } = "";

    /// <summary>Si el perfil dice que es persona moral con fines no lucrativos (la B-16 le toca).</summary>
    public bool EsNoLucrativa { get; set; }

    /// <summary>Gastos por función (servicios por programa y apoyo, 52.17) o, si no se dijo cuáles son de programas, por naturaleza.</summary>
    public bool PorFuncion { get; set; }

    /// <summary>No restringido, restringido temporalmente y permanentemente, siempre los tres (52.5).</summary>
    public List<SeccionDeActividadesDto> Secciones { get; set; } = [];

    public decimal CambioNetoTotal { get; set; }
    public decimal PatrimonioAlInicio { get; set; }
    public decimal PatrimonioAlFinal { get; set; }

    /// <summary>El comparativo: los mismos meses del año anterior (NIF B-9, párrafo 54.1 b), con las mismas restricciones.</summary>
    public bool HayAnterior { get; set; }
    public string Anterior { get; set; } = "";
    public decimal? CambioNetoTotalAnterior { get; set; }
    public decimal? PatrimonioAlFinalAnterior { get; set; }

    /// <summary>El patrimonio (capital contable) del estado de situación financiera: debe ser igual al final.</summary>
    public decimal PatrimonioDelBalance { get; set; }

    public RestriccionesDelPatrimonioDto Restricciones { get; set; } = new();
    public Dictionary<string, FichaNifDto> Fichas { get; set; } = [];
    public List<string> Avisos { get; set; } = [];
}

public class SeccionDeActividadesDto
{
    public string Clave { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Explicacion { get; set; } = "";
    public List<RenglonDeActividadesDto> Renglones { get; set; } = [];
    public decimal CambioNeto { get; set; }

    /// <summary>«Incremento» o «Disminución» en el patrimonio contable … (52.6).</summary>
    public string NombreDelCambio { get; set; } = "";
    public decimal PatrimonioAlInicio { get; set; }
    public decimal PatrimonioAlFinal { get; set; }
    public decimal? CambioNetoAnterior { get; set; }
    public decimal? PatrimonioAlFinalAnterior { get; set; }
}

public class RenglonDeActividadesDto
{
    public string Clave { get; set; } = "";
    public string Nombre { get; set; } = "";

    /// <summary>ingreso, gasto, reclasificacion o patrimonio.</summary>
    public string Clase { get; set; } = "";

    /// <summary>Positivo aumenta el patrimonio; los costos y gastos van en negativo.</summary>
    public decimal Importe { get; set; }
    public decimal? ImporteAnterior { get; set; }

    /// <summary>Las pólizas que lo forman, las más recientes primero (hasta 30).</summary>
    public List<PolizaDeFlujoDto> Polizas { get; set; } = [];
    public int TotalDePolizas { get; set; }
}

/// <summary>Lo que dice el despacho de una no lucrativa: cuentas (o prefijos, «302.04») de patrimonio restringido y de gastos de programas.</summary>
public class RestriccionesDelPatrimonioDto
{
    public List<string> Temporales { get; set; } = [];
    public List<string> Permanentes { get; set; } = [];
    public List<string> DeProgramas { get; set; } = [];
    public string? Nota { get; set; }
}

/// <summary>Las notas a los estados financieros: lo que se puede armar con la contabilidad y lo que falta que escriba el despacho.</summary>
public class NotasDto
{
    public int Anio { get; set; }
    public int Mes { get; set; }
    public bool HayContabilidad { get; set; }

    /// <summary>Con qué se compara el balance («31/12/2025») y los estados del periodo («enero a junio de 2025»); vacío si no hay.</summary>
    public string AnteriorDelBalance { get; set; } = "";
    public string AnteriorDelPeriodo { get; set; } = "";

    public List<NotaDto> Notas { get; set; } = [];

    /// <summary>Cuántos puntos «por completar» siguen sin texto.</summary>
    public int Faltan { get; set; }

    /// <summary>Los avisos de los cuatro estados: conviene resolverlos antes de entregar.</summary>
    public List<string> PorRevisar { get; set; } = [];
}

public class NotaDto
{
    public int Numero { get; set; }
    public string Titulo { get; set; } = "";

    /// <summary>Las NIF que la sustentan («C-1», «B-4, C-11»).</summary>
    public string Normas { get; set; } = "";

    public List<string> Parrafos { get; set; } = [];

    /// <summary>La integración: actual y, si hay, anterior.</summary>
    public List<RenglonDeNotaDto> Tabla { get; set; } = [];

    /// <summary>Lo que la contabilidad no sabe y debe escribir el despacho (con la norma que lo pide), y lo que ya escribió.</summary>
    public List<PendienteDeNotaDto> PorCompletar { get; set; } = [];
}

/// <summary>Un punto «por completar» de una nota: la pregunta y, si ya se escribió, la respuesta del despacho.</summary>
public class PendienteDeNotaDto
{
    /// <summary>Estable entre periodos («actividad», «autorizacion», «revela-C-4»): con ella se guarda el texto.</summary>
    public string Clave { get; set; } = "";
    public string Pregunta { get; set; } = "";
    public string? Texto { get; set; }

    /// <summary>Si el texto viene de un ejercicio anterior (se arrastra): de cuál. Conviene revisar que siga vigente.</summary>
    public int? DeAnio { get; set; }

    /// <summary>Si es de cada ejercicio (la fecha de autorización, los hechos posteriores): no se arrastra.</summary>
    public bool PorEjercicio { get; set; }
}

/// <summary>Lo que se guarda en un punto «por completar» (ver <see cref="IMiNegocioAppService.GuardarTextoDeNotaAsync"/>).</summary>
public class TextoDeNotaDto
{
    public int Anio { get; set; }
    public string Clave { get; set; } = "";
    public string? Texto { get; set; }
}

public class RenglonDeNotaDto
{
    public string Concepto { get; set; } = "";
    public decimal Actual { get; set; }
    public decimal? Anterior { get; set; }
    public bool Total { get; set; }
}

/// <summary>Una NIF en pocas palabras (resumen propio del compendio NIF 2026, con los párrafos que lo sustentan).</summary>
public class FichaNifDto
{
    public string Clave { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Que { get; set; } = "";
    public string Reconoce { get; set; } = "";
    public string Valua { get; set; } = "";
    public string Presenta { get; set; } = "";
    public string Revela { get; set; } = "";
    public List<string> Citas { get; set; } = [];
    public List<string> Relacionadas { get; set; } = [];
    public string Nota { get; set; } = "";
}

/// <summary>Activo a corto plazo, activo a largo plazo… (NIF B-6), con las normas de sus cuentas.</summary>
public class GrupoDelBalanceDto
{
    public string Nombre { get; set; } = "";
    public decimal Total { get; set; }
    public decimal? TotalAnterior { get; set; }
    public List<NormaDelBalanceDto> Normas { get; set; } = [];
}

/// <summary>Una NIF (principalmente de la serie C) con los rubros y cuentas que encuadran en ella.</summary>
public class NormaDelBalanceDto
{
    public string Clave { get; set; } = "";
    public string Nombre { get; set; } = "";
    public decimal Saldo { get; set; }
    public decimal? SaldoAnterior { get; set; }

    /// <summary>Otras NIF que también afectan a estas cuentas (D-1, D-4, D-5, C-13…).</summary>
    public List<string> TambienAplica { get; set; } = [];

    public List<RubroContableDto> Rubros { get; set; } = [];
}

public class SeccionDelBalanceDto
{
    /// <summary>activo, pasivo o capital.</summary>
    public string Clave { get; set; } = "";

    public string Nombre { get; set; } = "";
    public string Explicacion { get; set; } = "";
    public decimal Total { get; set; }
    public decimal? TotalAnterior { get; set; }

    /// <summary>Cada rubro con su saldo en el sentido de la sección (una depreciación acumulada resta del activo).</summary>
    public List<RubroContableDto> Rubros { get; set; } = [];

    /// <summary>Los mismos rubros, por corto y largo plazo (NIF B-6) y por la NIF de sus cuentas.</summary>
    public List<GrupoDelBalanceDto> Grupos { get; set; } = [];
}

public class ListaSatDto
{
    public bool Disponible { get; set; }

    /// <summary>Hasta cuándo trae información el listado, según el SAT («31 de diciembre de 2025»).</summary>
    public string? Corte { get; set; }

    public string Pagina { get; set; } = "";
}

public class ProveedoresDto
{
    public int Anio { get; set; }
    public int Mes { get; set; }
    public bool HayContabilidad { get; set; }

    /// <summary>Compras sin IVA de enero al mes, de todos los proveedores.</summary>
    public decimal ComprasDelAnio { get; set; }

    /// <summary>Lo que se les debe al cierre del mes (cuenta 201).</summary>
    public decimal SaldoTotal { get; set; }

    public List<ProveedorResumenDto> Proveedores { get; set; } = [];
    public DependenciaDto? Dependencia { get; set; }

    /// <summary>Facturas de compra de los últimos doce meses que podrían estar repetidas (mismo proveedor e importe, a pocos días).</summary>
    public List<PosibleDuplicadoDto> PosiblesDuplicados { get; set; } = [];

    /// <summary>Gastos que se repiten cada mes con el mismo proveedor y casi por lo mismo: suelen ser un contrato.</summary>
    public List<GastoRecurrenteDto> Recurrentes { get; set; } = [];
    public ListaSatDto Lista69B { get; set; } = new();
    public List<string> Avisos { get; set; } = [];
}

public class ProveedorResumenDto
{
    public string Rfc { get; set; } = "";
    public string Nombre { get; set; } = "";

    /// <summary>Compras sin IVA de enero al mes.</summary>
    public decimal ComprasDelAnio { get; set; }

    /// <summary>Lo que se le debe al cierre del mes (cuenta 201; negativo: saldo a favor o anticipo).</summary>
    public decimal Saldo { get; set; }

    /// <summary>% de las compras del año que se le hicieron a él.</summary>
    public decimal Concentracion { get; set; }

    /// <summary>A, B o C (Pareto de las compras del año).</summary>
    public string Clase { get; set; } = "";

    /// <summary>insumo, gasto, activo_fijo, financiero, anticipo u otro: lo que más se le compra.</summary>
    public string Tipo { get; set; } = "";

    public string TipoNombre { get; set; } = "";

    /// <summary>A qué va lo comprado, en % por tipo (insumo, gasto, activo_fijo…), de mayor a menor.</summary>
    public List<Entes.ParteDeLaMezclaDto> Mezcla { get; set; } = [];

    /// <summary>Días que en promedio pasan de la factura a crédito al pago (ponderado por importe); null sin compras a crédito pagadas.</summary>
    public int? DiasPromedioDePago { get; set; }

    /// <summary>% de las compras del año que fueron a crédito.</summary>
    public decimal PorcentajeACredito { get; set; }

    /// <summary>Definitivo, Presunto, Desvirtuado o Sentencia Favorable; null si no está en la lista 69-B.</summary>
    public string? Situacion69B { get; set; }

    /// <summary>grave, alerta o informativo.</summary>
    public string? Nivel69B { get; set; }
}

public class FichaDeProveedorDto : ProveedorResumenDto
{
    public int Anio { get; set; }
    public int Mes { get; set; }

    /// <summary>Su lugar entre los proveedores por compras del año (1 = al que más se le compra) y de cuántos.</summary>
    public int Lugar { get; set; }
    public int DeCuantos { get; set; }

    public decimal ComprasACredito { get; set; }
    public decimal ComprasDeContado { get; set; }
    public decimal PagadoEnElAnio { get; set; }
    public string? Explicacion69B { get; set; }

    public List<TramoDeAntiguedadDto> Antiguedad { get; set; } = [];
    public List<ComprasDelMesDto> PorMes { get; set; } = [];
    public List<ClasificacionDeCompraDto> Clasificacion { get; set; } = [];
    public List<OperacionConProveedorDto> Operaciones { get; set; } = [];
    public bool OperacionesRecortadas { get; set; }
    public ListaSatDto Lista69B { get; set; } = new();
    public List<string> Avisos { get; set; } = [];
}

public class TramoDeAntiguedadDto
{
    /// <summary>«0 a 30 días», «31 a 60 días», «61 a 90 días», «Más de 90 días».</summary>
    public string Tramo { get; set; } = "";

    public decimal Importe { get; set; }
}

public class ComprasDelMesDto
{
    /// <summary>AAAA-MM.</summary>
    public string Periodo { get; set; } = "";

    public decimal Compras { get; set; }
    public decimal Pagos { get; set; }
}

public class ClasificacionDeCompraDto
{
    public string Tipo { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Explicacion { get; set; } = "";
    public decimal Importe { get; set; }
    public decimal Porcentaje { get; set; }

    /// <summary>Las cuentas donde quedó lo comprado («115.01 Inventario»…).</summary>
    public List<string> Cuentas { get; set; } = [];
}

public class OperacionConProveedorDto
{
    public string Fecha { get; set; } = "";
    public string Poliza { get; set; } = "";
    public string Concepto { get; set; } = "";

    /// <summary>compra, pago u otro (nota de crédito, ajuste).</summary>
    public string Tipo { get; set; } = "";

    /// <summary>credito o contado (solo compras).</summary>
    public string? Forma { get; set; }

    /// <summary>Compras: sin IVA; pagos: lo que salió del banco o caja.</summary>
    public decimal Importe { get; set; }

    public decimal? Total { get; set; }
    public string? Uuid { get; set; }
    public string? Archivo { get; set; }
}

/// <summary>Ver <see cref="IMiNegocioAppService.GetTipoDeEntidadAsync"/>.</summary>
public class TipoDeEntidadDto
{
    public bool EsNoLucrativa { get; set; }

    public string Porque { get; set; } = "";
}
