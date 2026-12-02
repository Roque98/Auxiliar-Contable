using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// «Mi negocio → Platícame de…»: lo que el cliente cuenta por tema —sus proveedores frecuentes y cómo les compra, sus
/// clientes, inventarios, bancos, rentas, acreedores, préstamos…— uno por uno, porque pueden ser muchos. Lo ve quien ve
/// al cliente; lo cambia quien puede subir. Lo «nuevo» (que no está en los recomendados) lo revisa la IA y su revisión
/// queda en la memoria del negocio, que leen la conciliación y el asistente.
/// </summary>
public interface ILoQueCuentaAppService : IApplicationService
{
    /// <summary>Todo lo que ha contado el cliente, con su revisión.</summary>
    Task<LoQueCuentaDto> GetAsync(Guid organizacionId);

    /// <summary>Los temas recomendados, clasificados por estado financiero, y las cuentas del código agrupador.</summary>
    Task<List<GrupoDeTemasDto>> GetTemasAsync();

    /// <summary>Crea (sin Id) o cambia (con Id) una cosa.</summary>
    Task<CosaQueCuentaDto> GuardarAsync(Guid organizacionId, GuardarCosaQueCuentaDto entrada);

    Task QuitarAsync(Guid organizacionId, Guid id);
}

public class LoQueCuentaDto
{
    public List<CosaQueCuentaDto> Cosas { get; set; } = [];
    public bool PuedeEditar { get; set; }
    public int Maximo { get; set; }
    public int MaxTexto { get; set; }
}

public class CosaQueCuentaDto
{
    public Guid Id { get; set; }
    public string Tema { get; set; } = "";

    /// <summary>El nombre del tema («Acreedores», «Cuenta 205 · Acreedores diversos…» o «Nuevo»).</summary>
    public string NombreDelTema { get; set; } = "";

    public string Titulo { get; set; } = "";
    public string? Rfc { get; set; }
    public string Texto { get; set; } = "";
    public bool EsNueva { get; set; }

    /// <summary>pendiente (en la fila), revisada, sin_revisar (falló) o no_aplica (un tema recomendado).</summary>
    public string EstadoDeRevision { get; set; } = "";

    public string? Revision { get; set; }
    public string? Clasificacion { get; set; }
    public string? Cuenta { get; set; }
    public DateTime ActualizadoUtc { get; set; }
}

public class GuardarCosaQueCuentaDto
{
    public Guid? Id { get; set; }
    public string? Tema { get; set; }
    public string? Titulo { get; set; }
    public string? Rfc { get; set; }
    public string? Texto { get; set; }
}

public class GrupoDeTemasDto
{
    /// <summary>«Estado de situación financiera», «Estado de resultado integral» o «Más cuentas del catálogo».</summary>
    public string Estado { get; set; } = "";

    /// <summary>«Activo», «Pasivo», «Costos y gastos»…</summary>
    public string Seccion { get; set; } = "";

    public List<TemaDto> Temas { get; set; } = [];
}

public class TemaDto
{
    public string Clave { get; set; } = "";
    public string Nombre { get; set; } = "";

    /// <summary>Qué se le pregunta al cliente.</summary>
    public string Pregunta { get; set; } = "";

    /// <summary>El texto del botón: «Agregar proveedor».</summary>
    public string Agregar { get; set; } = "";

    /// <summary>Lleva RFC (proveedores, clientes, acreedores…).</summary>
    public bool ConRfc { get; set; }

    /// <summary>El rubro del código agrupador donde suele ir.</summary>
    public string? Cuenta { get; set; }
}
