using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace AuxiliarContable.Sistema;

/// <summary>
/// Bitácora del sistema, luz fiscal (Excel «Para claudio», hoja Sistema): cada CFDI del periodo con todo lo que trae
/// para filtrar (PPD/PUE, forma de pago, tipo, moneda, IVA por tasa, exento, no objeto, proporción, retenciones).
/// </summary>
public interface IBitacoraFiscalAppService : IApplicationService
{
    /// <summary>mes 1-12, o 0 para todo el año.</summary>
    Task<BitacoraFiscalDto> GetFacturasAsync(Guid organizacionId, int anio, int mes);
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
}

public class IvaPorTasaDto
{
    public string Tasa { get; set; } = "";
    public decimal Base { get; set; }
    public decimal Iva { get; set; }
}
