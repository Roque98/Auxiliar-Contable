using System;
using System.Linq;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace AuxiliarContable.Establecimientos;

/// <summary>
/// Un lugar donde opera el negocio cuando tiene más de uno (Excel «Para claudio», 30-dic-2026): matriz, sucursal,
/// bodega u oficina. Sirve para saber a qué municipio y estado le toca cada impuesto local (predial, ISN por centro de
/// trabajo, licencias) y para repartir el personal. El domicilio fiscal sigue saliendo de la constancia.
/// </summary>
public class Establecimiento : AuditedAggregateRoot<Guid>
{
    public static readonly string[] Tipos = ["matriz", "sucursal", "bodega", "oficina", "otro"];

    public Guid OrganizacionId { get; protected set; }
    public string Nombre { get; protected set; } = "";
    public string Tipo { get; protected set; } = "sucursal";
    public string? Domicilio { get; protected set; }
    public string? CodigoPostal { get; protected set; }
    public string? Municipio { get; protected set; }
    public string? Estado { get; protected set; }
    public DateTime? Apertura { get; protected set; }
    public DateTime? Cierre { get; protected set; }

    /// <summary>¿Se dio el aviso de apertura (o cierre) ante el SAT? (CFF 27, RCFF 29-VII y 30-IV).</summary>
    public bool AvisoAlSat { get; protected set; }

    public string? Notas { get; protected set; }

    protected Establecimiento()
    {
    }

    public Establecimiento(Guid id, Guid organizacionId) : base(id)
    {
        OrganizacionId = organizacionId;
    }

    public void Describir(string nombre, string tipo, string? domicilio, string? codigoPostal, string? municipio, string? estado,
        DateTime? apertura, DateTime? cierre, bool avisoAlSat, string? notas)
    {
        Nombre = Check.NotNullOrWhiteSpace(nombre, nameof(nombre), 150).Trim();
        Tipo = Tipos.Contains(tipo) ? tipo : throw new UserFriendlyException("Ese tipo de establecimiento no existe.");
        var cp = codigoPostal?.Trim();
        if (!string.IsNullOrEmpty(cp) && (cp.Length != 5 || !cp.All(char.IsDigit)))
        {
            throw new UserFriendlyException("El código postal lleva 5 dígitos.");
        }

        if (apertura is { } a && cierre is { } c && c < a)
        {
            throw new UserFriendlyException("El cierre no puede ser antes de la apertura.");
        }

        Domicilio = Texto(domicilio, 500);
        CodigoPostal = string.IsNullOrEmpty(cp) ? null : cp;
        Municipio = Texto(municipio, 100);
        Estado = Texto(estado, 60);
        Apertura = apertura;
        Cierre = cierre;
        AvisoAlSat = avisoAlSat;
        Notas = Texto(notas, 1000);
    }

    private static string? Texto(string? t, int max) =>
        string.IsNullOrWhiteSpace(t) ? null : t.Trim() is var s && s.Length > max ? s[..max] : t.Trim();
}
