using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace AuxiliarContable.Entes;

/// <summary>
/// Alguien con quien opera el negocio (proveedor, cliente, acreedor, banco, parte relacionada…), uno por RFC (30-dic-2026,
/// «Datos del cliente» del Excel «Para claudio»: «clasificarlo por ente y abrir más la banda en vez de decir quiénes son
/// tus proveedores»). Un mismo ente puede venderle mercancía, gasto y activo, y además comprarle: los papeles y el reparto
/// por cuenta se calculan de las pólizas y las facturas; aquí solo se guarda lo que no sale de ahí (su constancia, la
/// página para pedir factura, notas). Se da de alta solo con la primera factura o con su constancia.
/// </summary>
public class Ente : AuditedAggregateRoot<Guid>
{
    public const int MaxRfc = 13;
    public const int MaxNombre = 254;
    public const int MaxRegimen = 200;
    public const int MaxDomicilio = 500;
    public const int MaxActividad = 500;
    public const int MaxLiga = 500;
    public const int MaxNotas = 2000;

    public const string DeFactura = "factura";
    public const string DeConstancia = "constancia";
    public const string Manual = "manual";

    public Guid OrganizacionId { get; protected set; }
    public string Rfc { get; protected set; } = "";
    public string Nombre { get; protected set; } = "";
    public string? NombreComercial { get; protected set; }
    public string? Regimen { get; protected set; }
    public string? CodigoPostal { get; protected set; }
    public string? Domicilio { get; protected set; }

    /// <summary>A qué se dedica (de su constancia o lo que se sepa).</summary>
    public string? Actividad { get; protected set; }

    /// <summary>Página donde uno mismo saca la factura del ticket (gasolineras, tiendas departamentales…).</summary>
    public string? LigaDeFacturacion { get; protected set; }

    public string? Notas { get; protected set; }

    /// <summary>factura, constancia o manual: de dónde salieron sus datos.</summary>
    public string Origen { get; protected set; } = DeFactura;

    public DateTime? ConstanciaLeidaUtc { get; protected set; }

    protected Ente()
    {
    }

    public Ente(Guid id, Guid organizacionId, string rfc, string nombre, string origen) : base(id)
    {
        OrganizacionId = organizacionId;
        Rfc = NormalizarRfc(rfc);
        Nombre = Corta(Check.NotNullOrWhiteSpace(nombre, nameof(nombre)).Trim(), MaxNombre);
        Origen = origen;
    }

    public static string NormalizarRfc(string rfc)
    {
        var r = Check.NotNullOrWhiteSpace(rfc, nameof(rfc)).Trim().ToUpperInvariant();
        if (r.Length is < 12 or > MaxRfc)
        {
            throw new BusinessException("AuxiliarContable:RfcInvalido").WithData("rfc", r);
        }

        return r;
    }

    /// <summary>RFC genéricos (público en general, extranjeros): no son un ente.</summary>
    public static bool EsGenerico(string rfc) => rfc is "XAXX010101000" or "XEXX010101000";

    public void CambiarDatos(string nombre, string? nombreComercial, string? regimen, string? codigoPostal, string? domicilio,
        string? actividad, string? ligaDeFacturacion, string? notas)
    {
        Nombre = Corta(Check.NotNullOrWhiteSpace(nombre, nameof(nombre)).Trim(), MaxNombre);
        NombreComercial = Opcional(nombreComercial, MaxNombre);
        Regimen = Opcional(regimen, MaxRegimen);
        CodigoPostal = Opcional(codigoPostal, 5);
        Domicilio = Opcional(domicilio, MaxDomicilio);
        Actividad = Opcional(actividad, MaxActividad);
        LigaDeFacturacion = Opcional(ligaDeFacturacion, MaxLiga);
        Notas = Opcional(notas, MaxNotas);
    }

    /// <summary>Lo que trae la constancia manda sobre lo que se adivinó de la factura.</summary>
    public void TomarDeLaConstancia(string nombre, string? regimen, string? codigoPostal, DateTime ahoraUtc)
    {
        Nombre = Corta(Check.NotNullOrWhiteSpace(nombre, nameof(nombre)).Trim(), MaxNombre);
        Regimen = Opcional(regimen, MaxRegimen) ?? Regimen;
        CodigoPostal = Opcional(codigoPostal, 5) ?? CodigoPostal;
        Origen = DeConstancia;
        ConstanciaLeidaUtc = ahoraUtc;
    }

    private static string? Opcional(string? s, int max) => string.IsNullOrWhiteSpace(s) ? null : Corta(s.Trim(), max);

    private static string Corta(string s, int max) => s.Length <= max ? s : s[..max];
}
