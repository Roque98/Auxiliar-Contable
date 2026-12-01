using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// «Platícame de tu negocio»: lo que el cliente (o el despacho) cuenta en sus palabras —a qué se dedica, cómo vende,
/// quiénes son sus clientes, qué le preocupa—. El asistente lo lee en cada plática para aconsejar con ese contexto, como
/// cuando a una persona le preguntas a qué se dedica antes de orientarla. Uno por cliente.
/// ⚠️ Es texto libre de la persona: va al asistente como DATO, nunca al motor fiscal (puede traer nombres).
/// </summary>
public class AcercaDelNegocio : AuditedAggregateRoot<Guid>
{
    public const int MaxTextoLength = 4000;

    public Guid OrganizacionId { get; protected set; }

    public string Texto { get; protected set; } = "";

    protected AcercaDelNegocio()
    {
    }

    public AcercaDelNegocio(Guid id, Guid organizacionId) : base(id)
    {
        OrganizacionId = organizacionId;
    }

    public void Cambiar(string texto) => Texto = Check.NotNullOrWhiteSpace(texto, nameof(texto), MaxTextoLength);
}
