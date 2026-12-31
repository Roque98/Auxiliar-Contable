using System;
using System.Linq;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace AuxiliarContable.Personal;

/// <summary>
/// Un contrato del negocio (Excel «Para claudio», 30-dic-2026: «dar clasificación de acuerdo a los diversos contratos;
/// con proveedores, con clientes, acreedores, bancos, personal»). Se liga al ente por su RFC o a un trabajador, y puede
/// llevar el archivo (en la Bóveda, como control interno). Los contratos REPSE siguen en Nómina.
/// </summary>
public class Contrato : AuditedAggregateRoot<Guid>
{
    /// <summary>Con quién: la clasificación del Excel.</summary>
    public static readonly string[] Contrapartes = ["proveedor", "cliente", "acreedor", "banco", "personal", "socio", "interna", "otro"];

    /// <summary>De qué es (cada uno trae distinto tratamiento contable y fiscal).</summary>
    public static readonly string[] Clases =
    [
        "compraventa", "prestacion_de_servicios", "arrendamiento", "credito_o_prestamo", "laboral", "comision_o_mediacion",
        "suministro", "franquicia", "confidencialidad", "sociedad_o_asociacion", "comodato",
        // Política de la empresa (contraparte «interna»): reglas que el negocio se pone a sí mismo y a su personal
        "reglamento_interior", "politica_interna", "otro",
    ];

    public Guid OrganizacionId { get; protected set; }
    public string Titulo { get; protected set; } = "";
    public string Contraparte { get; protected set; } = "otro";
    public string Clase { get; protected set; } = "otro";

    /// <summary>RFC del ente con quien se firmó (si es un ente).</summary>
    public string? Rfc { get; protected set; }

    public string? NombreDeLaContraparte { get; protected set; }
    public Guid? TrabajadorId { get; protected set; }
    public DateTime? Inicio { get; protected set; }
    public DateTime? Fin { get; protected set; }
    public decimal? Monto { get; protected set; }

    /// <summary>unico, mensual, bimestral, trimestral, anual, otro.</summary>
    public string? Periodicidad { get; protected set; }

    public Guid? DocumentoId { get; protected set; }
    public string? Notas { get; protected set; }

    protected Contrato()
    {
    }

    public Contrato(Guid id, Guid organizacionId) : base(id)
    {
        OrganizacionId = organizacionId;
    }

    public void Describir(string titulo, string contraparte, string clase, string? rfc, string? nombreDeLaContraparte, Guid? trabajadorId,
        DateTime? inicio, DateTime? fin, decimal? monto, string? periodicidad, Guid? documentoId, string? notas)
    {
        Titulo = Check.NotNullOrWhiteSpace(titulo, nameof(titulo), 200).Trim();
        Contraparte = Contrapartes.Contains(contraparte) ? contraparte : "otro";
        Clase = Clases.Contains(clase) ? clase : "otro";
        var r = rfc?.Trim().ToUpperInvariant();
        Rfc = r is { Length: 12 or 13 } ? r : null;
        NombreDeLaContraparte = Texto(nombreDeLaContraparte, 254);
        TrabajadorId = trabajadorId;
        if (inicio is not null && fin is not null && fin < inicio)
        {
            throw new UserFriendlyException("El fin del contrato no puede ser antes del inicio.");
        }

        Inicio = inicio?.Date;
        Fin = fin?.Date;
        Monto = monto is > 0 ? monto : null;
        Periodicidad = periodicidad is "unico" or "mensual" or "bimestral" or "trimestral" or "anual" or "otro" ? periodicidad : null;
        DocumentoId = documentoId;
        Notas = Texto(notas, 2000);
    }

    private static string? Texto(string? t, int max)
    {
        var v = t?.Trim();
        return string.IsNullOrEmpty(v) ? null : v.Length > max ? v[..max] : v;
    }
}
