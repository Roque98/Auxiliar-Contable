using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace AuxiliarContable.LibrosContables;

/// <summary>
/// «Contabilidad» (hoja «contabilidad y notas» del Excel): la contabilidad formal como en un sistema contable. Aquí, el
/// catálogo de cuentas del cliente, que se puede subir desde el principio aunque todavía no haya pólizas.
/// </summary>
public interface ILibrosContablesAppService : IApplicationService
{
    Task<CatalogoContableDto> GetCatalogoAsync(Guid organizacionId);
}

public class CatalogoContableDto
{
    /// <summary>Nombre del XML que se subió (null = no hay catálogo propio: se usa el código agrupador del SAT).</summary>
    public string? Archivo { get; set; }
    public DateTime? SubidoUtc { get; set; }
    /// <summary>Inicio de operaciones según la constancia (AAAA-MM-DD): desde ahí empiezan los periodos.</summary>
    public string? InicioDeOperaciones { get; set; }
    public List<CuentaDelCatalogoDto> Cuentas { get; set; } = [];
    public List<string> Avisos { get; set; } = [];
}

public class CuentaDelCatalogoDto
{
    public string NumCta { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public string CodAgrup { get; set; } = "";
    public string? SubCtaDe { get; set; }
    public int Nivel { get; set; }
    /// <summary>D deudora, A acreedora.</summary>
    public string Naturaleza { get; set; } = "";
}
