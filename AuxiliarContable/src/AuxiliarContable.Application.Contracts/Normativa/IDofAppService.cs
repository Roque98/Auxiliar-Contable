using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace AuxiliarContable.Normativa;

/// <summary>«Mis leyes → DOF»: lo que publicó el Diario Oficial, clasificado, para ver qué cambia en las leyes que usamos.</summary>
public interface IDofAppService : IApplicationService
{
    /// <summary>Notas entre dos fechas (máximo un año), de la relevancia indicada hacia arriba.</summary>
    Task<NotasDelDofDto> GetNotasAsync(DateOnly desde, DateOnly hasta, int relevanciaMinima);
}

public class NotasDelDofDto
{
    public DateOnly Desde { get; set; }
    public DateOnly Hasta { get; set; }
    /// <summary>Fecha más reciente que ya se leyó del DOF (null = todavía nada).</summary>
    public DateOnly? UltimaLeida { get; set; }
    public List<NotaDelDofDto> Notas { get; set; } = [];
}

public class NotaDelDofDto
{
    public int CodNota { get; set; }
    public DateOnly Fecha { get; set; }
    public string Edicion { get; set; } = "";
    public string Organismo { get; set; } = "";
    public string Titulo { get; set; } = "";
    public string Materia { get; set; } = "";
    public string Accion { get; set; } = "";
    public int Relevancia { get; set; }
    public List<string> Leyes { get; set; } = [];
    public string Motivo { get; set; } = "";
    public string Liga { get; set; } = "";
}
