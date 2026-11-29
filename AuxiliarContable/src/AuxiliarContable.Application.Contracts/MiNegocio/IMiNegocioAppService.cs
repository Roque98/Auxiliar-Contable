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

    Task<ProveedoresDto> GetProveedoresAsync(Guid organizacionId, int anio, int mes);

    Task<FichaDeProveedorDto> GetProveedorAsync(Guid organizacionId, int anio, int mes, string rfc);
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

    public List<SeccionDelBalanceDto> Secciones { get; set; } = [];
    public List<string> Avisos { get; set; } = [];
}

public class SeccionDelBalanceDto
{
    /// <summary>activo, pasivo o capital.</summary>
    public string Clave { get; set; } = "";

    public string Nombre { get; set; } = "";
    public string Explicacion { get; set; } = "";
    public decimal Total { get; set; }

    /// <summary>Cada rubro con su saldo en el sentido de la sección (una depreciación acumulada resta del activo).</summary>
    public List<RubroContableDto> Rubros { get; set; } = [];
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

    /// <summary>insumo, gasto, activo_fijo, financiero, anticipo u otro: lo que más se le compra.</summary>
    public string Tipo { get; set; } = "";

    public string TipoNombre { get; set; } = "";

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
