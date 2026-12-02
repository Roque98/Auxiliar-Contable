using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace AuxiliarContable.Concentrado;

/// <summary>
/// «Vistazo rápido»: lo que tiene y lo que debe el cliente, resumido, y los vistazos que eligió del catálogo (cuentas o
/// temas). Solo se elige lo del catálogo. Lo ve quien ve al cliente; elegir o quitar, quien puede subir.
/// </summary>
public interface IVistazosAppService : IApplicationService
{
    Task<VistazoRapidoDto> GetAsync(Guid organizacionId, int anio, int mes);

    /// <summary>El catálogo de vistazos, agrupado (lo que tienes, lo que debes, capital, resultados del año, cuentas).</summary>
    Task<List<GrupoDeVistazosDto>> GetCatalogoAsync();

    Task<VistazoRapidoDto> AgregarAsync(Guid organizacionId, int anio, int mes, string clave);

    Task<VistazoRapidoDto> QuitarAsync(Guid organizacionId, int anio, int mes, string clave);
}

public class VistazoRapidoDto
{
    public int Anio { get; set; }
    public int Mes { get; set; }
    public bool HayContabilidad { get; set; }

    /// <summary>Todo lo que tiene (activo) y todo lo que debe (pasivo) al cierre del mes, y el mes anterior.</summary>
    public decimal LoQueTienes { get; set; }
    public decimal LoQueTienesAntes { get; set; }
    public decimal LoQueDebes { get; set; }
    public decimal LoQueDebesAntes { get; set; }

    public List<VistazoDto> Vistazos { get; set; } = [];

    /// <summary>Si son los de siempre (el cliente todavía no elige los suyos).</summary>
    public bool PorOmision { get; set; }

    public bool PuedeElegir { get; set; }
    public int Maximo { get; set; }
    public List<string> Avisos { get; set; } = [];
}

public class VistazoDto
{
    public string Clave { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Grupo { get; set; } = "";
    public string Explicacion { get; set; } = "";

    /// <summary>Al cierre del mes (o, en resultados, lo acumulado del año) en su sentido normal: positivo es lo esperado.</summary>
    public decimal Saldo { get; set; }

    /// <summary>Lo mismo al cierre del mes anterior.</summary>
    public decimal SaldoAnterior { get; set; }

    /// <summary>Entró (aumentó) y salió (disminuyó) en el mes, en su sentido.</summary>
    public decimal Aumentos { get; set; }
    public decimal Disminuciones { get; set; }

    /// <summary>Las cuentas que suma (para abrirlas en el auxiliar).</summary>
    public List<string> Cuentas { get; set; } = [];
}

public class GrupoDeVistazosDto
{
    public string Grupo { get; set; } = "";
    public string? Seccion { get; set; }
    public List<VistazoDelCatalogoDto> Vistazos { get; set; } = [];
}

public class VistazoDelCatalogoDto
{
    public string Clave { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Explicacion { get; set; } = "";
}
