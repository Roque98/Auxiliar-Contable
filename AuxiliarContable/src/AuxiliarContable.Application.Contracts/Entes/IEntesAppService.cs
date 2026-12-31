using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace AuxiliarContable.Entes;

/// <summary>
/// «Entes» de Mi negocio: con quién opera el negocio, uno por RFC, sin partirlo en proveedores y clientes. Cada uno con
/// lo que se le compra y se le vende, a qué cuentas va (mercancía, gasto, activo…), lo que se debe y su constancia.
/// </summary>
public interface IEntesAppService : IApplicationService
{
    /// <summary>Todos los entes con operaciones de enero al mes (o dados de alta). Los nuevos de las facturas se dan de alta solos.</summary>
    Task<EntesDto> GetListAsync(Guid organizacionId, int anio, int mes);

    /// <summary>Alta o cambio de los datos que no salen de las facturas (nombre comercial, domicilio, liga para facturar, notas…).</summary>
    Task<EnteDto> GuardarAsync(Guid organizacionId, GuardarEnteDto entrada);

    /// <summary>Lee la constancia de situación fiscal (PDF del SAT) y da de alta o completa el ente. El archivo no se guarda.</summary>
    Task<EnteDto> LeerConstanciaAsync(Guid organizacionId, Volo.Abp.Content.IRemoteStreamContent archivo);
}

public class EntesDto
{
    public int Anio { get; set; }
    public int Mes { get; set; }
    public bool HayContabilidad { get; set; }
    public List<EnteDto> Entes { get; set; } = [];

    /// <summary>Cuántos se dieron de alta solos en esta consulta (primera factura).</summary>
    public int NuevosDeFacturas { get; set; }

    public List<string> Avisos { get; set; } = [];
}

public class EnteDto
{
    public string Rfc { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string? NombreComercial { get; set; }
    public string? Regimen { get; set; }
    public string? CodigoPostal { get; set; }
    public string? Domicilio { get; set; }
    public string? Actividad { get; set; }
    public string? LigaDeFacturacion { get; set; }
    public string? Notas { get; set; }

    /// <summary>factura, constancia o manual.</summary>
    public string Origen { get; set; } = "";

    public bool TieneConstancia { get; set; }

    /// <summary>proveedor (le compra), cliente (le vende), le_debe (saldo por pagar), le_deben (saldo por cobrar).</summary>
    public List<string> Papeles { get; set; } = [];

    /// <summary>Compras sin IVA de enero al mes (según pólizas; sin contabilidad, según facturas).</summary>
    public decimal ComprasDelAnio { get; set; }

    public decimal VentasDelAnio { get; set; }

    /// <summary>Lo que el negocio le debe al cierre del mes.</summary>
    public decimal LeDebes { get; set; }

    /// <summary>Lo que el ente le debe al negocio al cierre del mes.</summary>
    public decimal TeDebe { get; set; }

    /// <summary>A qué va lo que se le compra, en % (mercancía o insumo, gasto, activo fijo, financiero…).</summary>
    public List<ParteDeLaMezclaDto> Mezcla { get; set; } = [];

    /// <summary>Lo más representativo que se le compra (descripción de las facturas, por importe).</summary>
    public List<string> LoQueSeLeCompra { get; set; } = [];

    public List<string> LoQueSeLeVende { get; set; } = [];
    public int Facturas { get; set; }
    public string? Situacion69B { get; set; }
    public string? Nivel69B { get; set; }
    public string? Gobierno { get; set; }

    /// <summary>Contratos del negocio con este RFC.</summary>
    public int Contratos { get; set; }
}

public class ParteDeLaMezclaDto
{
    public string Tipo { get; set; } = "";
    public string Nombre { get; set; } = "";
    public decimal Porcentaje { get; set; }
    public decimal Importe { get; set; }

    /// <summary>Las cuentas donde quedó («601.84 Otros gastos generales»…).</summary>
    public List<string> Cuentas { get; set; } = [];

    /// <summary>Cómo se trata en ISR y en IVA, y su fundamento.</summary>
    public string Isr { get; set; } = "";
    public string Iva { get; set; } = "";
    public string Fundamento { get; set; } = "";
}

public class GuardarEnteDto
{
    public string Rfc { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string? NombreComercial { get; set; }
    public string? Regimen { get; set; }
    public string? CodigoPostal { get; set; }
    public string? Domicilio { get; set; }
    public string? Actividad { get; set; }
    public string? LigaDeFacturacion { get; set; }
    public string? Notas { get; set; }
}
