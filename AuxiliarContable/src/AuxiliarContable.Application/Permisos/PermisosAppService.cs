using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AuxiliarContable.Autorizacion;
using AuxiliarContable.Concentrado;
using AuxiliarContable.MiNegocio;
using AuxiliarContable.Organizaciones;
using AuxiliarContable.PerfilesFiscales;
using Microsoft.AspNetCore.Authorization;

namespace AuxiliarContable.Permisos;

/// <summary>Ver <see cref="IPermisosAppService"/>.</summary>
[Authorize]
public class PermisosAppService : AuxiliarContableAppService, IPermisosAppService
{
    private readonly Autorizador _autorizador;
    private readonly IPerfilFiscalAppService _perfiles;

    public PermisosAppService(Autorizador autorizador, IPerfilFiscalAppService perfiles)
    {
        _autorizador = autorizador;
        _perfiles = perfiles;
    }

    public async Task<PermisosDelNegocioDto> GetAsync(Guid organizacionId, string? giro = null, string? municipio = null)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        var perfil = await _perfiles.GetAsync(organizacionId);
        string? Campo(string clave) => perfil.Campos.FirstOrDefault(c => c.Clave == clave)?.Valor;
        var domicilio = Campo(CamposDelPerfil.DomicilioFiscal);
        var actividades = ClasificadorScian.Actividades(Campo(CamposDelPerfil.ActividadesEconomicas));
        var principal = ClasificadorScian.Sugerir(actividades).FirstOrDefault()?.Actividad ?? actividades.FirstOrDefault() ?? Campo(CamposDelPerfil.Giro);
        return Armar(domicilio, principal, giro, municipio);
    }

    /// <summary>La lista de permisos para un domicilio y una actividad (o el giro y municipio que se pidan).</summary>
    public static PermisosDelNegocioDto Armar(string? domicilio, string? actividad, string? giroPedido, string? municipioPedido)
    {
        var cat = CatalogoDePermisos.Morelos;
        var dto = new PermisosDelNegocioDto
        {
            Uma = cat.Uma, Fuente = cat.Fuente,
            Giros = cat.Giros.Select(g => new OpcionDePermisosDto { Clave = g.Clave, Nombre = g.Nombre }).ToList(),
            Municipios = cat.Municipios.OrderBy(m => m.Nombre).Select(m => new OpcionDePermisosDto { Clave = m.Inegi, Nombre = m.Nombre }).ToList(),
        };

        var mun = CatalogoDePermisos.Buscar(municipioPedido);
        if (mun is null)
        {
            dto.Estado = IsnPorEstado.Buscar(domicilio)?.Clave ?? "";
            mun = CatalogoDePermisos.MunicipioDe(domicilio);
            dto.MunicipioDelDomicilio = mun is not null;
            if (mun is null)
            {
                dto.Nota = dto.Estado is "" or "MOR"
                    ? "No encontramos tu municipio en el domicilio fiscal: elígelo de la lista."
                    : "Por ahora el catálogo de permisos cubre Morelos. Si tu negocio está en Morelos, elige el municipio.";
                return dto;
            }
        }

        dto.Estado = "MOR";
        dto.Cubierto = true;
        dto.MunicipioInegi = mun.Inegi;
        dto.Municipio = mun.Nombre;

        var g = cat.Giros.FirstOrDefault(x => x.Clave == giroPedido);
        if (g is null)
        {
            g = CatalogoDePermisos.GiroDe(actividad);
            dto.Actividad = g is null ? null : actividad;
        }

        if (g is null)
        {
            dto.Nota = "Sin actividad en el perfil no sabemos tu giro: sube tu constancia o elige el giro de la lista.";
            return dto;
        }

        dto.Giro = g.Clave;
        dto.GiroNombre = g.Nombre;
        dto.TemasAparte = g.Aparte.Length > 0 ? g.Aparte : null;
        if (!mun.Giros.TryGetValue(g.Clave, out var c))
        {
            return dto;
        }

        dto.AperturaSinAlcoholUma = c.AperturaSin;
        dto.AperturaConAlcoholUma = g.Alcohol == "no" ? null : c.AperturaCon;
        dto.ImpactoAmbiental = c.ImpactoAmbiental is "" or "—" ? null : c.ImpactoAmbiental;

        PermisoDto Municipal(string clave, string nombre, string periodicidad, CatalogoDePermisos.Concepto x, bool obligatorio = false)
        {
            var min = x.Uma ?? x.Min;
            var max = x.Uma ?? x.Max ?? x.Min;
            var sinCuota = min is null;
            return new PermisoDto
            {
                Clave = clave, Nombre = nombre, Autoridad = $"Ayuntamiento de {mun.Nombre}", Periodicidad = periodicidad, Concepto = x.Texto,
                UmaMin = min, UmaMax = max, PesosMin = Pesos(min, cat.Uma), PesosMax = Pesos(max, cat.Uma), Fundamento = x.Fundamento,
                SinCuota = sinCuota,
                Nota = sinCuota && obligatorio ? "La Ley de Ingresos no le pone cuota, pero el trámite es obligatorio: guarda la licencia o el acuse." : null,
            };
        }

        dto.Municipales.Add(Municipal("M-FUNC", "Licencia de funcionamiento", "Alta y refrendo anual (primer bimestre)", c.Funcionamiento, obligatorio: true));
        if (c.ProteccionCivil.Hay)
        {
            dto.Municipales.Add(Municipal("M-PC", "Protección civil municipal (opinión o dictamen de riesgo)", "Al abrir y cada año", c.ProteccionCivil));
        }

        if (c.UsoDeSuelo.Hay)
        {
            dto.Municipales.Add(Municipal("M-SUELO", "Uso de suelo", "Al abrir o cambiar de local", c.UsoDeSuelo));
        }

        if (c.Ambiental.Hay)
        {
            dto.Municipales.Add(Municipal("M-AMB", "Ecología o licencia ambiental municipal", "Según el reglamento municipal", c.Ambiental));
        }

        if (c.Sanitario.Hay)
        {
            dto.Municipales.Add(Municipal("M-SANIT", "Sanitario municipal", "Según el reglamento municipal", c.Sanitario));
        }

        if (g.Alcohol != "no" && c.Alcohol.Texto.Length > 0 && !c.Alcohol.Texto.StartsWith("No aplica", StringComparison.Ordinal))
        {
            dto.Municipales.Add(new PermisoDto
            {
                Clave = "M-ALC", Nombre = "Licencia de bebidas alcohólicas", Autoridad = $"Ayuntamiento de {mun.Nombre}",
                Periodicidad = "Licencia nueva y refrendo anual", Concepto = c.Alcohol.Texto,
                UmaMin = c.Alcohol.NuevaMin, UmaMax = c.Alcohol.NuevaMax ?? c.Alcohol.NuevaMin,
                PesosMin = Pesos(c.Alcohol.NuevaMin, cat.Uma), PesosMax = Pesos(c.Alcohol.NuevaMax ?? c.Alcohol.NuevaMin, cat.Uma),
                Fundamento = c.Alcohol.Fundamento, SinCuota = c.Alcohol.NuevaMin is null, SoloSiVendeAlcohol = g.Alcohol == "opcional",
                Nota = c.Alcohol.RefrendoMin is { } r ? $"Refrendo anual: {r:N0}–{c.Alcohol.RefrendoMax ?? r:N0} UMA. El inspector pide las facturas de la mercancía alcohólica en existencia." : null,
            });
        }

        foreach (var e in cat.Estatal.Where(e => e.Giros.Contains("*") || e.Giros.Contains(g.Clave)))
        {
            dto.Estatales.Add(new PermisoDto
            {
                Clave = e.Clave, Nombre = e.Obligacion, Autoridad = e.Autoridad, Periodicidad = e.Periodicidad, Concepto = e.Cuota,
                Fundamento = e.Fundamento, Nota = e.Quien, SoloSiVendeAlcohol = e.Tema == "Bebidas alcohólicas" && g.Alcohol == "opcional",
            });
        }

        return dto;
    }

    private static decimal? Pesos(decimal? uma, decimal valor) => uma is { } u ? Math.Round(u * valor, 0) : null;
}
