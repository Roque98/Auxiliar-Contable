using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace AuxiliarContable.LibrosContables;

/// <summary>
/// «Contabilidad» (hoja «contabilidad y notas» del Excel): la contabilidad formal como en un sistema contable. Aquí, el
/// catálogo de cuentas del cliente, que se puede subir desde el principio aunque todavía no haya pólizas.
/// </summary>
public interface ILibrosContablesAppService : IApplicationService
{
    Task<CatalogoContableDto> GetCatalogoAsync(Guid organizacionId);

    /// <summary>Las pólizas capturadas a mano del mes (solo despacho).</summary>
    Task<List<PolizaManualDto>> GetPolizasManualesAsync(Guid organizacionId, int anio, int mes);

    /// <summary>Crea (Id nulo) o cambia una póliza a mano. Tiene que cuadrar: cargos = abonos.</summary>
    Task<PolizaManualDto> GuardarPolizaAsync(Guid organizacionId, GuardarPolizaManualDto input);

    Task BorrarPolizaAsync(Guid organizacionId, Guid polizaId);

    /// <summary>Kárdex a costo promedio con los conceptos de las facturas: compras entran, ventas salen.</summary>
    Task<InventarioDto> GetInventarioAsync(Guid organizacionId, int anio, bool porClave);
}

public class PolizaManualDto
{
    public Guid Id { get; set; }
    public string Tipo { get; set; } = "";
    public int Numero { get; set; }
    public string Fecha { get; set; } = "";
    public string Concepto { get; set; } = "";
    public List<MovimientoManualDto> Movimientos { get; set; } = [];
    public string? Capturo { get; set; }
}

public class MovimientoManualDto
{
    public string Cuenta { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Texto { get; set; } = "";
    public decimal Debe { get; set; }
    public decimal Haber { get; set; }
}

public class GuardarPolizaManualDto
{
    public Guid? Id { get; set; }
    public string Tipo { get; set; } = "Diario";
    public string Fecha { get; set; } = "";
    public string Concepto { get; set; } = "";
    public List<MovimientoManualDto> Movimientos { get; set; } = [];
}

public class InventarioDto
{
    public int Anio { get; set; }
    public List<ProductoDeInventarioDto> Productos { get; set; } = [];
    public List<string> Avisos { get; set; } = [];
}

public class ProductoDeInventarioDto
{
    public string Clave { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public string Unidad { get; set; } = "";
    /// <summary>Segmento del catálogo de productos del SAT (dos primeros dígitos de la clave).</summary>
    public string Familia { get; set; } = "";
    /// <summary>Mercancía (se compra y se vende), Solo ventas o Consumo (solo se compra).</summary>
    public string Clase { get; set; } = "";
    public decimal ExistenciaInicial { get; set; }
    public decimal ValorInicial { get; set; }
    public decimal Entradas { get; set; }
    public decimal Salidas { get; set; }
    public decimal ExistenciaFinal { get; set; }
    public decimal CostoPromedio { get; set; }
    public decimal ValorFinal { get; set; }
    public decimal CostoDeVentas { get; set; }
    public decimal ImporteVendido { get; set; }
    /// <summary>En algún momento salió más de lo que había (falta inventario inicial o compras sin factura).</summary>
    public bool Negativo { get; set; }
    public List<RenglonDeKardexDto> Kardex { get; set; } = [];
}

public class RenglonDeKardexDto
{
    public string Fecha { get; set; } = "";
    public string Movimiento { get; set; } = "";
    public string? Uuid { get; set; }
    public string Contraparte { get; set; } = "";
    public decimal Cantidad { get; set; }
    public decimal CostoUnitario { get; set; }
    public decimal Existencia { get; set; }
    public decimal Saldo { get; set; }
}

public class CatalogoContableDto
{
    /// <summary>Nombre del XML que se subió (null = no hay catálogo propio: se usa el código agrupador del SAT).</summary>
    public string? Archivo { get; set; }
    public DateTime? SubidoUtc { get; set; }
    /// <summary>Inicio de operaciones según la constancia (AAAA-MM-DD): desde ahí empiezan los periodos.</summary>
    public string? InicioDeOperaciones { get; set; }
    public List<CuentaDelCatalogoDto> Cuentas { get; set; } = [];
    public List<string> Avisos { get; set; } = [];
}

public class CuentaDelCatalogoDto
{
    public string NumCta { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public string CodAgrup { get; set; } = "";
    public string? SubCtaDe { get; set; }
    public int Nivel { get; set; }
    /// <summary>D deudora, A acreedora.</summary>
    public string Naturaleza { get; set; } = "";
}
