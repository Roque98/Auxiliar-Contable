using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace AuxiliarContable.Normativa.Dof;

/// <summary>Una nota tal como la publica el SIDOF.</summary>
public record NotaPublicada(int CodNota, DateOnly Fecha, string Edicion, string Organismo, string Titulo);

/// <summary>El índice del día del DOF (API pública del SIDOF).</summary>
public interface IDiarioOficial
{
    Task<IReadOnlyList<NotaPublicada>> NotasDelDiaAsync(DateOnly fecha, CancellationToken cancellationToken = default);
}
