using System;
using System.Linq;
using System.Threading.Tasks;
using AuxiliarContable.Normativa.Dof;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;

namespace AuxiliarContable.Normativa;

/// <summary>Lo publicado en el DOF es información pública: lo ve cualquiera con sesión.</summary>
[Authorize]
public class DofAppService : AuxiliarContableAppService, IDofAppService
{
    public const int Tope = 3000;
    private readonly IRepository<NotaDelDof, Guid> _notas;

    public DofAppService(IRepository<NotaDelDof, Guid> notas)
    {
        _notas = notas;
    }

    public async Task<NotasDelDofDto> GetNotasAsync(DateOnly desde, DateOnly hasta, int relevanciaMinima)
    {
        if (hasta < desde || hasta.DayNumber - desde.DayNumber > 366)
        {
            throw new UserFriendlyException("Elige un periodo de un año o menos.");
        }

        var q = await _notas.GetQueryableAsync();
        var notas = await AsyncExecuter.ToListAsync(q
            .Where(n => n.Fecha >= desde && n.Fecha <= hasta && n.Relevancia >= relevanciaMinima)
            .OrderByDescending(n => n.Fecha).ThenByDescending(n => n.Relevancia).ThenBy(n => n.CodNota)
            .Take(Tope));
        var ultima = await AsyncExecuter.FirstOrDefaultAsync(q.OrderByDescending(n => n.Fecha).Select(n => (DateOnly?)n.Fecha));
        return new NotasDelDofDto
        {
            Desde = desde, Hasta = hasta, UltimaLeida = ultima,
            Notas = notas.Select(n => new NotaDelDofDto
            {
                CodNota = n.CodNota, Fecha = n.Fecha, Edicion = n.Edicion, Organismo = n.Organismo, Titulo = n.Titulo,
                Materia = n.Materia, Accion = n.Accion, Relevancia = n.Relevancia,
                Leyes = n.Leyes.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList(), Motivo = n.Motivo,
                Liga = $"https://www.dof.gob.mx/nota_detalle.php?codigo={n.CodNota}&fecha={n.Fecha:dd/MM/yyyy}",
            }).ToList(),
        };
    }
}
