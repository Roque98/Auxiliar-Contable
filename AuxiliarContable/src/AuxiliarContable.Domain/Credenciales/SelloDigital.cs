using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace AuxiliarContable.Credenciales;

/// <summary>
/// Un certificado de sello digital (CSD) del cliente, el que usa para timbrar facturas: puede tener varios (uno por
/// sucursal o por sistema de facturación). Como la e.firma: el .cer, el .key y su contraseña van cifrados con
/// <see cref="CifradorDeCredenciales"/>; el RFC, el número de certificado y la vigencia, en claro para avisar.
/// </summary>
public class SelloDigital : AuditedAggregateRoot<Guid>
{
    public const int MaxNombreLength = 60;
    public const string CampoCer = "sello.cer";
    public const string CampoKey = "sello.key";
    public const string CampoContrasena = "sello.contrasena";

    public Guid OrganizacionId { get; protected set; }

    /// <summary>«Matriz», «Sucursal Centro», «Sistema de facturación»…</summary>
    public string Nombre { get; protected set; } = "";

    public byte[] CerCifrado { get; protected set; } = [];
    public byte[] KeyCifrado { get; protected set; } = [];
    public byte[] ContrasenaCifrada { get; protected set; } = [];
    public string? Rfc { get; protected set; }
    public string? NumeroDeCertificado { get; protected set; }
    public DateTime VigenteDesdeUtc { get; protected set; }
    public DateTime VigenteHastaUtc { get; protected set; }

    protected SelloDigital()
    {
    }

    public SelloDigital(Guid id, Guid organizacionId) : base(id)
    {
        OrganizacionId = organizacionId;
    }

    public void Poner(string nombre, byte[] cer, byte[] key, byte[] contrasena, DatosDeEfirma datos)
    {
        Nombre = Check.NotNullOrWhiteSpace(nombre, nameof(nombre), MaxNombreLength).Trim();
        CerCifrado = cer;
        KeyCifrado = key;
        ContrasenaCifrada = contrasena;
        Rfc = datos.Rfc;
        NumeroDeCertificado = datos.NumeroDeCertificado;
        VigenteDesdeUtc = datos.VigenteDesdeUtc;
        VigenteHastaUtc = datos.VigenteHastaUtc;
    }
}
