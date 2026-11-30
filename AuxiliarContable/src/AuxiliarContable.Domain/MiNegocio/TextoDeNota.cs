using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// Lo que el despacho escribe en una nota a los estados financieros donde la contabilidad no sabe la respuesta (la
/// actividad, quién autorizó la emisión, la fórmula de costo de los inventarios…). Una por cliente, ejercicio y punto
/// «por completar» (su clave estable, p. ej. «actividad» o «revela-C-4»). Lo que no cambia de un año a otro se arrastra
/// al siguiente ejercicio hasta que se reescriba; lo que es de cada ejercicio, no.
/// </summary>
public class TextoDeNota : AuditedAggregateRoot<Guid>
{
    public const int MaxClaveLength = 60;
    public const int MaxTextoLength = 4000;

    public Guid OrganizacionId { get; protected set; }
    public int Anio { get; protected set; }
    public string Clave { get; protected set; } = "";
    public string Texto { get; protected set; } = "";

    protected TextoDeNota()
    {
    }

    public TextoDeNota(Guid id, Guid organizacionId, int anio, string clave) : base(id)
    {
        OrganizacionId = organizacionId;
        Anio = anio;
        Clave = Check.NotNullOrWhiteSpace(clave, nameof(clave), MaxClaveLength);
    }

    public void Cambiar(string texto) => Texto = Check.NotNullOrWhiteSpace(texto, nameof(texto), MaxTextoLength);
}
