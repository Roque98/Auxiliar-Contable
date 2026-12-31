using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace AuxiliarContable.Sistema;

/// <summary>
/// Bitácora del sistema, luz fiscal (Excel «Para claudio», hoja Sistema): cada CFDI del periodo con todo lo que trae
/// para filtrar (PPD/PUE, forma de pago, tipo, moneda, IVA por tasa, exento, no objeto, proporción, retenciones).
/// </summary>
public interface IBitacoraFiscalAppService : IApplicationService
{
    /// <summary>mes 1-12, o 0 para todo el año.</summary>
    Task<BitacoraFiscalDto> GetFacturasAsync(Guid organizacionId, int anio, int mes);

    /// <summary>Los movimientos de las pólizas ya generadas del mes (mes 0 = todo el año), renglón por renglón, para filtrarlos por cuenta.</summary>
    Task<BitacoraContableDto> GetPolizasAsync(Guid organizacionId, int anio, int mes);

    /// <summary>Lo informativo: los complementos de pago del mes con las facturas que pagan (parcialidad y saldos) y sus PDF.</summary>
    Task<ComplementosDelMesDto> GetComplementosAsync(Guid organizacionId, int anio, int mes);

    /// <summary>Los complementos de pago del mes en un .zip: una carpeta por complemento con su XML y PDF y los de las facturas que paga.</summary>
    Task<IRemoteStreamContent> GetComplementosZipAsync(Guid organizacionId, int anio, int mes);
}

public class BitacoraFiscalDto
{
    public int Anio { get; set; }
    public int Mes { get; set; }
    public string? RfcDelCliente { get; set; }
    public List<FacturaFiscalDto> Facturas { get; set; } = [];
    /// <summary>CFDI del periodo que no se pudieron leer (archivo dañado o no es XML).</summary>
    public int SinLeer { get; set; }
    /// <summary>Hay más CFDI de los que caben en una consulta: se muestra el tope.</summary>
    public bool Recortada { get; set; }
}

public class FacturaFiscalDto
{
    public Guid DocumentoId { get; set; }
    public string? Uuid { get; set; }
    public DateOnly? Fecha { get; set; }
    /// <summary>emitida o recibida (respecto al RFC del cliente).</summary>
    public string Sentido { get; set; } = "recibida";
    public string Tipo { get; set; } = "I";
    public string? SerieFolio { get; set; }
    public string ContraparteRfc { get; set; } = "";
    public string? ContraparteNombre { get; set; }
    public string? RegimenEmisor { get; set; }
    public string? UsoCfdi { get; set; }
    public string? MetodoPago { get; set; }
    public string? FormaPago { get; set; }
    public string Moneda { get; set; } = "MXN";
    public decimal TipoDeCambio { get; set; }
    public decimal SubTotal { get; set; }
    public decimal Descuento { get; set; }
    public decimal Total { get; set; }
    public List<IvaPorTasaDto> Tasas { get; set; } = [];
    public decimal BaseExenta { get; set; }
    public decimal BaseNoObjeto { get; set; }
    public decimal IvaRetenido { get; set; }
    public decimal IsrRetenido { get; set; }
    public decimal Ieps { get; set; }
    public decimal? Proporcion { get; set; }
    /// <summary>«16», «8», «7», «0», «exento», «no_objeto».</summary>
    public List<string> Tratamientos { get; set; } = [];
    public string? PrimerConcepto { get; set; }
    public int Conceptos { get; set; }
    public int DocumentosPagados { get; set; }

    /// <summary>El PDF que se subió con el mismo UUID, si lo hay.</summary>
    public Guid? PdfId { get; set; }
}

public class IvaPorTasaDto
{
    public string Tasa { get; set; } = "";
    public decimal Base { get; set; }
    public decimal Iva { get; set; }
}

public class BitacoraContableDto
{
    public int Anio { get; set; }
    public int Mes { get; set; }
    /// <summary>Meses del periodo que todavía no tienen pólizas generadas.</summary>
    public List<int> MesesSinPolizas { get; set; } = [];
    public List<RenglonContableDto> Renglones { get; set; } = [];
}

/// <summary>Un cargo o abono de una póliza, con los datos de la póliza repetidos para poder filtrar.</summary>
public class RenglonContableDto
{
    public int Mes { get; set; }
    /// <summary>Id de la operación que originó la póliza (vacío en las de cierre).</summary>
    public string Operacion { get; set; } = "";
    /// <summary>Ingresos, Egresos o Diario.</summary>
    public string Tipo { get; set; } = "";
    public int Numero { get; set; }
    public string Fecha { get; set; } = "";
    public string Concepto { get; set; } = "";
    public string? Uuid { get; set; }
    public string? Categoria { get; set; }
    public string? Rfc { get; set; }
    public string? Forma { get; set; }
    public string Cuenta { get; set; } = "";
    public string Nombre { get; set; } = "";
    public decimal Debe { get; set; }
    public decimal Haber { get; set; }
    public string Texto { get; set; } = "";
}

public class ComplementosDelMesDto
{
    public int Anio { get; set; }
    public int Mes { get; set; }
    public List<ComplementoDto> Complementos { get; set; } = [];
    public bool Recortada { get; set; }
}

public class ComplementoDto
{
    public Guid DocumentoId { get; set; }
    public Guid? PdfId { get; set; }
    public string? Uuid { get; set; }
    public DateOnly? Fecha { get; set; }

    /// <summary>emitido (cobro a un cliente) o recibido (pago a un proveedor).</summary>
    public string Sentido { get; set; } = "";
    public string ContraparteRfc { get; set; } = "";
    public string? ContraparteNombre { get; set; }
    public List<PagoDelComplementoDto> Pagos { get; set; } = [];
}

public class PagoDelComplementoDto
{
    public string? Fecha { get; set; }
    public string? Forma { get; set; }
    public string? Moneda { get; set; }
    public decimal Monto { get; set; }
    public List<FacturaPagadaDto> Facturas { get; set; } = [];
}

public class FacturaPagadaDto
{
    public string Uuid { get; set; } = "";
    public string? SerieFolio { get; set; }
    public int? Parcialidad { get; set; }
    public decimal SaldoAnterior { get; set; }
    public decimal Pagado { get; set; }
    public decimal SaldoInsoluto { get; set; }

    /// <summary>El XML y el PDF de la factura pagada, si están en la bóveda.</summary>
    public Guid? DocumentoId { get; set; }
    public Guid? PdfId { get; set; }
}

