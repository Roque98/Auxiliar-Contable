using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AuxiliarContable.Autorizacion;
using AuxiliarContable.Concentrado;
using AuxiliarContable.MiNegocio;
using AuxiliarContable.Organizaciones;
using AuxiliarContable.PerfilesFiscales;
using AuxiliarContable.Proveedores;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Linq;

namespace AuxiliarContable.Permisos;

/// <summary>Ver <see cref="IPermisosAppService"/>.</summary>
[Authorize]
public class PermisosAppService : AuxiliarContableAppService, IPermisosAppService
{
    /// <summary>ClaveProdServ de bebidas alcohólicas (cerveza, vino, licores…): 502022xx.</summary>
    public const string ClaveDeAlcohol = "502022";

    private readonly Autorizador _autorizador;
    private readonly IPerfilFiscalAppService _perfiles;
    private readonly IRepository<ExpedienteDePermisos, Guid> _expedientes;
    private readonly IRepository<RenglonDeCfdi, Guid> _renglones;
    private readonly IAsyncQueryableExecuter _ejecutor;

    public PermisosAppService(Autorizador autorizador, IPerfilFiscalAppService perfiles, IRepository<ExpedienteDePermisos, Guid> expedientes,
        IRepository<RenglonDeCfdi, Guid> renglones, IAsyncQueryableExecuter ejecutor)
    {
        _autorizador = autorizador;
        _perfiles = perfiles;
        _expedientes = expedientes;
        _renglones = renglones;
        _ejecutor = ejecutor;
    }

    public async Task<PermisosDelNegocioDto> GetAsync(Guid organizacionId, string? giro = null, string? municipio = null)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        var perfil = await _perfiles.GetAsync(organizacionId);
        string? Campo(string clave) => perfil.Campos.FirstOrDefault(c => c.Clave == clave)?.Valor;
        var domicilio = Campo(CamposDelPerfil.DomicilioFiscal);
        var actividades = ClasificadorScian.Actividades(Campo(CamposDelPerfil.ActividadesEconomicas));
        var principal = ClasificadorScian.Sugerir(actividades).FirstOrDefault()?.Actividad ?? actividades.FirstOrDefault() ?? Campo(CamposDelPerfil.Giro);
        var exp = CalendarioDePermisos.Leer((await _expedientes.FirstOrDefaultAsync(x => x.OrganizacionId == organizacionId))?.Datos);
        var dto = Armar(domicilio, principal, string.IsNullOrWhiteSpace(giro) ? exp.Giro : giro, string.IsNullOrWhiteSpace(municipio) ? exp.Municipio : municipio);

        var quien = await _autorizador.QuienMiraAsync();
        dto.PuedeEditar = quien.Puede(organizacionId, AccionEnOrganizacion.Subir);
        dto.EsDespacho = quien.Equipo;
        var hoy = DateOnly.FromDateTime(Clock.Now);
        dto.Registros = exp.Registros.Select(r => ADto(r, hoy)).OrderBy(r => r.Dias ?? int.MaxValue).ToList();
        foreach (var p in dto.Municipales.Concat(dto.Estatales))
        {
            if (!exp.Registros.Any(r => r.Clave == p.Clave))
            {
                dto.SinRegistro.Add(p.Clave);
            }
        }

        dto.TieneLicenciaDeAlcohol = exp.Registros.Any(r => r.Clave == "M-ALC" && CalendarioDePermisos.Estado(r, hoy) != CalendarioDePermisos.Vencido);
        var rfc = Campo(CamposDelPerfil.Rfc)?.Trim().ToUpperInvariant() ?? "";
        if (rfc.Length > 0)
        {
            var desde = hoy.AddYears(-1);
            dto.CompraAlcohol = await _ejecutor.AnyAsync((await _renglones.GetQueryableAsync())
                .Where(r => r.OrganizacionId == organizacionId && r.ReceptorRfc == rfc && r.Fecha >= desde && r.ClaveProdServ.StartsWith(ClaveDeAlcohol)));
        }

        return dto;
    }

    public async Task<PermisosDelNegocioDto> ElegirAsync(Guid organizacionId, ElegirGiroYMunicipioDto entrada)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Subir);
        var (fila, exp) = await ExpedienteAsync(organizacionId);
        exp.Giro = CatalogoDePermisos.Morelos.Giros.FirstOrDefault(g => g.Clave == entrada.Giro)?.Clave;
        exp.Municipio = CatalogoDePermisos.Buscar(entrada.Municipio)?.Inegi;
        await GuardarAsync(fila, exp);
        return await GetAsync(organizacionId);
    }

    public async Task<PermisosDelNegocioDto> GuardarRegistroAsync(Guid organizacionId, GuardarRegistroDePermisoDto entrada)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Subir);
        var quien = await _autorizador.QuienMiraAsync();
        var clave = (entrada.Clave ?? "").Trim().ToUpperInvariant();
        var catalogo = CatalogoDePermisos.Morelos;
        var nombre = clave switch
        {
            "M-FUNC" => "Licencia de funcionamiento",
            "M-PC" => "Protección civil municipal",
            "M-SUELO" => "Uso de suelo",
            "M-AMB" => "Ecología o licencia ambiental municipal",
            "M-SANIT" => "Sanitario municipal",
            "M-ALC" => "Licencia de bebidas alcohólicas",
            CalendarioDePermisos.Multa => Corto(entrada.Nombre, 200) ?? "Multa o sello",
            "OTRO" => Corto(entrada.Nombre, 200) ?? throw new UserFriendlyException("Di qué permiso es."),
            _ => catalogo.Estatal.FirstOrDefault(e => e.Clave == clave)?.Obligacion ?? throw new UserFriendlyException("Ese permiso no está en el catálogo."),
        };
        if (entrada.Emitido is { } em && entrada.Vence is { } ve && ve < em && clave != CalendarioDePermisos.Multa)
        {
            throw new UserFriendlyException("La fecha de vencimiento es anterior a la de emisión.");
        }

        var (fila, exp) = await ExpedienteAsync(organizacionId);
        var r = string.IsNullOrWhiteSpace(entrada.Id) ? null : exp.Registros.FirstOrDefault(x => x.Id == entrada.Id);
        if (r is null)
        {
            if (exp.Registros.Count >= 60)
            {
                throw new UserFriendlyException("Son demasiados registros: quita los que ya no sirven.");
            }

            r = new CalendarioDePermisos.Registro { Id = GuidGenerator.Create().ToString("N")[..12] };
            exp.Registros.Add(r);
        }

        r.Clave = clave;
        r.Nombre = nombre;
        r.Folio = Corto(entrada.Folio, 60);
        r.Emitido = entrada.Emitido;
        r.Vence = entrada.Vence;
        r.DocumentoId = entrada.DocumentoId;
        r.Nota = Corto(entrada.Nota, 500);
        r.Atendida = entrada.Atendida;
        r.CapturadoPor = quien.Equipo ? "despacho" : "cliente";
        r.Confirmado = quien.Equipo;
        r.ConfirmadoUtc = quien.Equipo ? Clock.Now.ToUniversalTime() : null;
        await GuardarAsync(fila, exp);
        return await GetAsync(organizacionId);
    }

    public async Task<PermisosDelNegocioDto> ConfirmarRegistroAsync(Guid organizacionId, string registroId)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Subir);
        if (!(await _autorizador.QuienMiraAsync()).Equipo)
        {
            throw new UserFriendlyException("Lo confirma el despacho.");
        }

        var (fila, exp) = await ExpedienteAsync(organizacionId);
        var r = exp.Registros.FirstOrDefault(x => x.Id == registroId) ?? throw new UserFriendlyException("Ese registro ya no existe.");
        r.Confirmado = true;
        r.ConfirmadoUtc = Clock.Now.ToUniversalTime();
        await GuardarAsync(fila, exp);
        return await GetAsync(organizacionId);
    }

    public async Task<PermisosDelNegocioDto> QuitarRegistroAsync(Guid organizacionId, string registroId)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Subir);
        var (fila, exp) = await ExpedienteAsync(organizacionId);
        exp.Registros.RemoveAll(x => x.Id == registroId);
        await GuardarAsync(fila, exp);
        return await GetAsync(organizacionId);
    }

    public static RegistroDePermisoDto ADto(CalendarioDePermisos.Registro r, DateOnly hoy)
    {
        var limite = CalendarioDePermisos.Limite(r);
        return new RegistroDePermisoDto
        {
            Id = r.Id, Clave = r.Clave, Nombre = r.Nombre, Folio = r.Folio, Emitido = r.Emitido, Vence = r.Vence, Limite = limite,
            Dias = limite is { } l ? l.DayNumber - hoy.DayNumber : null, Estado = CalendarioDePermisos.Estado(r, hoy),
            DocumentoId = r.DocumentoId, CapturadoPor = r.CapturadoPor, Confirmado = r.Confirmado, Nota = r.Nota, Atendida = r.Atendida,
        };
    }

    private async Task<(ExpedienteDePermisos Fila, CalendarioDePermisos.Expediente Datos)> ExpedienteAsync(Guid organizacionId)
    {
        var fila = await _expedientes.FirstOrDefaultAsync(x => x.OrganizacionId == organizacionId)
                   ?? new ExpedienteDePermisos(GuidGenerator.Create(), organizacionId);
        return (fila, CalendarioDePermisos.Leer(fila.Datos));
    }

    private async Task GuardarAsync(ExpedienteDePermisos fila, CalendarioDePermisos.Expediente exp)
    {
        fila.Cambiar(CalendarioDePermisos.Escribir(exp));
        if (fila.CreationTime == default)
        {
            await _expedientes.InsertAsync(fila, autoSave: true);
        }
        else
        {
            await _expedientes.UpdateAsync(fila, autoSave: true);
        }
    }

    private static string? Corto(string? s, int max) =>
        string.IsNullOrWhiteSpace(s) ? null : s.Trim().Length > max ? s.Trim()[..max] : s.Trim();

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
