using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;

namespace AuxiliarContable.Normativa.Dof;

/// <summary>
/// Lee el DOF de los últimos días y guarda lo nuevo ya clasificado. Repasa varios días hacia atrás porque la edición
/// vespertina y las extraordinarias salen tarde, y si un día el SIDOF no respondió se recupera en la siguiente vuelta.
/// </summary>
public class VigiaDelDof : ITransientDependency
{
    /// <summary>Días hacia atrás en cada vuelta; la primera vez llena desde <see cref="Inicio"/>.</summary>
    public const int DiasHaciaAtras = 4;
    public static readonly DateOnly Inicio = new(2026, 12, 1);

    private readonly IDiarioOficial _dof;
    private readonly IRepository<NotaDelDof, Guid> _notas;
    private readonly IGuidGenerator _guids;
    public ILogger<VigiaDelDof> Logger { get; set; } = NullLogger<VigiaDelDof>.Instance;

    public VigiaDelDof(IDiarioOficial dof, IRepository<NotaDelDof, Guid> notas, IGuidGenerator guids)
    {
        _dof = dof;
        _notas = notas;
        _guids = guids;
    }

    /// <summary>Devuelve cuántas notas nuevas guardó.</summary>
    public async Task<int> RevisarAsync(DateOnly hoy, CancellationToken cancellationToken = default)
    {
        var hayAlgo = await _notas.AnyAsync(cancellationToken);
        var desde = hayAlgo ? hoy.AddDays(-DiasHaciaAtras) : Inicio;
        var nuevas = 0;
        for (var dia = desde; dia <= hoy; dia = dia.AddDays(1))
        {
            var publicadas = await _dof.NotasDelDiaAsync(dia, cancellationToken);
            if (publicadas.Count == 0) continue;
            var codigos = publicadas.Select(p => p.CodNota).ToList();
            var guardadas = await _notas.GetListAsync(n => codigos.Contains(n.CodNota), cancellationToken: cancellationToken);
            var ya = guardadas.Select(n => n.CodNota).ToHashSet();
            // Si las reglas cambiaron, lo ya guardado de estos días se vuelve a clasificar.
            foreach (var g in guardadas)
            {
                var c = ClasificadorDelDof.Clasificar(g.Organismo, g.Titulo);
                if (c.Relevancia != g.Relevancia || c.Materia != g.Materia || string.Join(",", c.Leyes) != g.Leyes)
                {
                    g.Clasificar(c);
                    await _notas.UpdateAsync(g, cancellationToken: cancellationToken);
                }
            }
            foreach (var p in publicadas.Where(p => !ya.Contains(p.CodNota)).DistinctBy(p => p.CodNota))
            {
                var c = ClasificadorDelDof.Clasificar(p.Organismo, p.Titulo);
                await _notas.InsertAsync(new NotaDelDof(_guids.Create(), p.CodNota, p.Fecha, p.Edicion, p.Organismo, p.Titulo, c), cancellationToken: cancellationToken);
                nuevas++;
                if (c.Relevancia >= 2)
                {
                    Logger.LogInformation("DOF {Fecha} ({Relevancia}) {Titulo}", p.Fecha, c.Relevancia, p.Titulo);
                }
            }
        }

        return nuevas;
    }
}
