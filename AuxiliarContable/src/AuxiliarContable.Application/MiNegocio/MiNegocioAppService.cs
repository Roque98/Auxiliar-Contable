using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AuxiliarContable.Autorizacion;
using AuxiliarContable.Concentrado;
using AuxiliarContable.Documentos;
using AuxiliarContable.Organizaciones;
using AuxiliarContable.PerfilesFiscales;
using AuxiliarContable.Proveedores;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Linq;

namespace AuxiliarContable.MiNegocio;

/// <summary>Ver <see cref="IMiNegocioAppService"/>.</summary>
[Authorize]
public class MiNegocioAppService : AuxiliarContableAppService, IMiNegocioAppService
{
    public const int MaxOperaciones = 300;

    private readonly Autorizador _autorizador;
    private readonly HojaContable _hoja;
    private readonly ListaSat69B _lista;
    private readonly IRepository<Documento, Guid> _documentos;
    private readonly IAsyncQueryableExecuter _ejecutor;
    private readonly IRepository<RenglonDeCfdi, Guid> _renglones;
    private readonly LectorDeRenglones _lector;
    private readonly IPerfilFiscalAppService _perfiles;
    private readonly IRepository<Contabilidad.ConciliacionBancaria, Guid> _conciliaciones;
    private readonly IRepository<DeclaracionDeRentas, Guid> _declaraciones;
    private readonly IRepository<TextoDeNota, Guid> _textos;
    private readonly IRepository<Organizacion, Guid> _organizaciones;
    private readonly IRepository<RestriccionesDelPatrimonio, Guid> _restricciones;
    private readonly IRepository<AcercaDelNegocio, Guid> _acercaDelNegocio;

    public const int MaxProductos = 200;

    public MiNegocioAppService(Autorizador autorizador, HojaContable hoja, ListaSat69B lista, IRepository<Documento, Guid> documentos,
        IAsyncQueryableExecuter ejecutor, IRepository<RenglonDeCfdi, Guid> renglones, LectorDeRenglones lector, IPerfilFiscalAppService perfiles,
        IRepository<Contabilidad.ConciliacionBancaria, Guid> conciliaciones, IRepository<DeclaracionDeRentas, Guid> declaraciones, IRepository<TextoDeNota, Guid> textos,
        IRepository<Organizacion, Guid> organizaciones, IRepository<RestriccionesDelPatrimonio, Guid> restricciones,
        IRepository<AcercaDelNegocio, Guid> acercaDelNegocio)
    {
        _acercaDelNegocio = acercaDelNegocio;
        _restricciones = restricciones;
        _organizaciones = organizaciones;
        _textos = textos;
        _declaraciones = declaraciones;
        _conciliaciones = conciliaciones;
        _renglones = renglones;
        _lector = lector;
        _perfiles = perfiles;
        _autorizador = autorizador;
        _hoja = hoja;
        _lista = lista;
        _documentos = documentos;
        _ejecutor = ejecutor;
    }

    // ------------------------------------------------------------------------------------------- balance

    public Task<BalanceGeneralDto> GetBalanceAsync(Guid organizacionId, int anio, int mes) => BalanceAsync(organizacionId, anio, mes, comparar: true);

    private static readonly string[] NombresDeMes =
        ["enero", "febrero", "marzo", "abril", "mayo", "junio", "julio", "agosto", "septiembre", "octubre", "noviembre", "diciembre"];

    /// <summary>El periodo acumulado con que se compara el año anterior: «el ejercicio 2025» o «enero a junio de 2025».</summary>
    private static string Periodo(int anio, int mes) => mes == 12 ? $"el ejercicio {anio}" : $"enero a {NombresDeMes[mes - 1]} de {anio}";

    /// <summary>
    /// El balance; con <paramref name="comparar"/>, junto al del cierre del año anterior (o, si los saldos de apertura son de
    /// enero, junto a ellos) y encuadrado en las NIF. <paramref name="soloApertura"/>: solo los saldos de apertura.
    /// </summary>
    private async Task<BalanceGeneralDto> BalanceAsync(Guid organizacionId, int anio, int mes, bool comparar, bool soloApertura = false)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        Validar(anio, mes);
        var libro = await _hoja.LibroAsync(organizacionId, anio, mes);
        if (soloApertura)
        {
            libro = libro with { Movimientos = [], Meses = 0, Avisos = [] };
        }
        var dto = new BalanceGeneralDto
        {
            Anio = anio, Mes = mes, HayContabilidad = libro.Meses > 0, MesesConPolizas = libro.Meses, UltimaContabilizacionUtc = libro.Ultima,
            Desde = libro.ClaveApertura is { } ca ? $"saldos de apertura de {ca % 100:00}/{ca / 100}" : libro.Movimientos.Count > 0
                ? $"las pólizas desde {libro.Movimientos.Min(m => m.Clave) % 100:00}/{libro.Movimientos.Min(m => m.Clave) / 100} (sin saldos de apertura)"
                : "",
        };
        dto.Avisos.AddRange(libro.Avisos);
        if (libro.ClaveApertura == null && libro.Meses > 0)
        {
            dto.Avisos.Add("No hay saldos de apertura: el balance solo trae lo registrado en la plataforma y puede no cuadrar con el real. Captúralos en la mesa de trabajo.");
        }

        var saldos = HojaContable.Saldos(libro, null, conApertura: true);
        // Cada sección con su sentido: el activo en deudor, el pasivo y el capital en acreedor; una cuenta en contra
        // (depreciación acumulada, estimación de cuentas incobrables) resta de su sección.
        SeccionDelBalanceDto Seccion(string clave, string nombre, string explicacion, char digito, bool deudora)
        {
            var s = new SeccionDelBalanceDto { Clave = clave, Nombre = nombre, Explicacion = explicacion };
            foreach (var g in saldos.Where(x => x.Key.Length > 0 && x.Key[0] == digito).GroupBy(x => HojaContable.Rubro(x.Key))
                         .OrderBy(g => g.Key, StringComparer.Ordinal))
            {
                var cuentas = g.Select(x => new SaldoDeCuentaDto
                    {
                        Clave = x.Key, Nombre = HojaContable.DelCatalogo(x.Key)?.Nombre ?? x.Key,
                        Saldo = Math.Round(deudora ? x.Value.Debe - x.Value.Haber : x.Value.Haber - x.Value.Debe, 2),
                    })
                    .Where(c => c.Saldo != 0).OrderBy(c => c.Clave, StringComparer.Ordinal).ToList();
                if (cuentas.Count == 0)
                {
                    continue;
                }

                var cat = HojaContable.DelCatalogo(g.Key);
                s.Rubros.Add(new RubroContableDto
                {
                    Clave = g.Key, Nombre = cat?.Nombre ?? $"Cuenta {g.Key}", Grupo = cat?.Seccion ?? "", Nif = cat?.Nif ?? "",
                    Saldo = Math.Round(cuentas.Sum(c => c.Saldo), 2), Cuentas = cuentas,
                });
            }

            return s;
        }

        var activo = Seccion("activo", "Activo", "Lo que la empresa tiene y le deben: bancos, clientes, inventarios, activo fijo (NIF B-6).", '1', deudora: true);
        var pasivo = Seccion("pasivo", "Pasivo", "Lo que la empresa debe: proveedores, acreedores, impuestos por pagar, préstamos (NIF C-9 y C-19).", '2', deudora: false);
        var capital = Seccion("capital", "Capital", "Lo que es de los dueños: lo aportado y las utilidades o pérdidas acumuladas (NIF C-11).", '3', deudora: false);

        // Los resultados (ingresos, costos y gastos) todavía no traspasados son parte del capital
        decimal Resultado(Func<int, bool> cuando) => Math.Round(libro.Movimientos
            .Where(m => cuando(m.Clave) && "4567".Contains(m.M.Cuenta[0])).Sum(m => m.M.Haber - m.M.Debe), 2);
        // Con apertura a mitad del año, sus cuentas de resultados traen lo de enero a ese mes: son del ejercicio
        var aperturaDelEjercicio = Math.Round(AperturaDelEjercicio(libro, anio).Sum(a => a.Acreedor - a.Deudor), 2);
        var delEjercicio = Resultado(c => c >= anio * 100 + 1) + aperturaDelEjercicio;
        var anteriores = Resultado(c => c < anio * 100 + 1)
                         + Math.Round(libro.Apertura.Where(a => a.Cuenta.Length > 0 && "4567".Contains(a.Cuenta[0])).Sum(a => a.Acreedor - a.Deudor), 2)
                         - aperturaDelEjercicio;
        if (anteriores != 0)
        {
            capital.Rubros.Add(new RubroContableDto
            {
                Clave = "resultado_anterior", Nombre = "Resultados de años anteriores sin traspasar", Grupo = "Capital contable", Nif = "C-11",
                Saldo = anteriores, Virtual = true,
            });
        }

        capital.Rubros.Add(new RubroContableDto
        {
            Clave = "resultado_del_ejercicio", Nombre = $"Resultado del ejercicio {anio} (de enero a {mes:00})", Grupo = "Capital contable", Nif = "B-3",
            Saldo = delEjercicio, Virtual = true,
        });

        foreach (var s in new[] { activo, pasivo, capital })
        {
            s.Total = Math.Round(s.Rubros.Sum(r => r.Saldo), 2);
            dto.Secciones.Add(s);
        }

        dto.Activo = activo.Total;
        dto.Pasivo = pasivo.Total;
        dto.Capital = capital.Total;
        dto.Diferencia = Math.Round(dto.Activo - dto.Pasivo - dto.Capital, 2);
        if (dto.HayContabilidad && Math.Abs(dto.Diferencia) >= 1)
        {
            dto.Avisos.Add($"El balance no cuadra por {dto.Diferencia:N2}: falta capturar algo (saldos de apertura incompletos o un mes sin pólizas).");
        }

        if (!comparar)
        {
            return dto;
        }

        // Comparativo: el cierre del año anterior; si no hay contabilidad de ese año pero la apertura es de enero, ella
        BalanceGeneralDto? previo = null;
        var cierre = await BalanceAsync(organizacionId, anio - 1, 12, comparar: false);
        if (cierre.HayContabilidad || cierre.Activo != 0 || cierre.Pasivo != 0 || cierre.Capital != 0)
        {
            (previo, dto.Anterior) = (cierre, $"31/12/{anio - 1}");
        }
        else if (libro.ClaveApertura == anio * 100 + 1)
        {
            (previo, dto.Anterior) = (await BalanceAsync(organizacionId, anio, 1, comparar: false, soloApertura: true), $"los saldos de apertura (31/12/{anio - 1})");
        }

        if (previo != null)
        {
            dto.HayAnterior = true;
            (dto.ActivoAnterior, dto.PasivoAnterior, dto.CapitalAnterior) = (previo.Activo, previo.Pasivo, previo.Capital);
            foreach (var s in dto.Secciones)
            {
                var ps = previo.Secciones.FirstOrDefault(x => x.Clave == s.Clave);
                s.TotalAnterior = ps?.Total ?? 0;
                foreach (var r in s.Rubros)
                {
                    r.SaldoAnterior = ps?.Rubros.FirstOrDefault(x => x.Clave == r.Clave)?.Saldo ?? 0;
                }

                // Lo que tenía saldo el año pasado y hoy no, también va (en cero)
                foreach (var pr in ps?.Rubros.Where(x => s.Rubros.All(r => r.Clave != x.Clave)) ?? [])
                {
                    s.Rubros.Add(new RubroContableDto { Clave = pr.Clave, Nombre = pr.Nombre, Grupo = pr.Grupo, Nif = pr.Nif, Virtual = pr.Virtual, SaldoAnterior = pr.Saldo });
                }

                s.Rubros = s.Rubros.OrderBy(r => r.Virtual).ThenBy(r => r.Virtual ? "" : r.Clave, StringComparer.Ordinal).ToList();
            }
        }

        await EncuadrarEnNifAsync(organizacionId, dto);
        if (dto.HayAnterior)
        {
            foreach (var g in dto.Secciones.SelectMany(s => s.Grupos))
            {
                foreach (var n in g.Normas)
                {
                    n.SaldoAnterior = Math.Round(n.Rubros.Sum(r => r.SaldoAnterior ?? 0), 2);
                }

                g.TotalAnterior = Math.Round(g.Normas.Sum(n => n.SaldoAnterior ?? 0), 2);
            }
        }

        return dto;
    }

    /// <summary>
    /// El árbol por NIF: cada sección por corto y largo plazo (B-6) y, dentro, por la norma de sus cuentas (serie C, con
    /// las D que también aplican); las fichas de cada norma, la serie E por su actividad, y el número y nombre de cada
    /// cuenta en su catálogo propio si lo subió (si no, el código agrupador del SAT).
    /// </summary>
    private async Task EncuadrarEnNifAsync(Guid organizacionId, BalanceGeneralDto dto)
    {
        var claves = new HashSet<string>(StringComparer.Ordinal) { "A", "B-6" };
        dto.PorActividad = await PorActividadAsync(organizacionId);
        var noLucrativa = dto.PorActividad.Contains("B-16");
        foreach (var s in dto.Secciones)
        {
            // Lo que tiene saldo y, en cero, el resto de los rubros del código agrupador de la sección: así se ve toda la
            // estructura por NIF aunque todavía no haya información (solo en el árbol; los totales no cambian).
            var digito = s.Clave switch { "activo" => '1', "pasivo" => '2', _ => '3' };
            var enCero = RubrosDelCatalogo(digito, noLucrativa).Where(c => s.Rubros.All(r => r.Clave != c.Codigo))
                .Select(c => new RubroContableDto { Clave = c.Codigo, Nombre = c.Nombre, Grupo = c.Seccion, Nif = c.Nif });
            var todos = s.Rubros.Concat(enCero).OrderBy(r => r.Virtual).ThenBy(r => r.Virtual ? "" : r.Clave, StringComparer.Ordinal);
            foreach (var g in todos.GroupBy(r => r.Grupo.Length > 0 ? r.Grupo : s.Nombre))
            {
                s.Grupos.Add(new GrupoDelBalanceDto
                {
                    Nombre = g.Key, Total = Math.Round(g.Sum(r => r.Saldo), 2),
                    Normas = PorNorma(g, claves, r => r.Virtual ? (r.Clave == "resultado_del_ejercicio" ? "C-11, B-3" : "C-11") : r.Nif),
                });
            }
        }

        claves.UnionWith(dto.PorActividad);
        dto.Fichas = Fichas(claves);
        (dto.Catalogo, dto.CatalogoArchivo) = await CatalogoPropioAsync(organizacionId,
            dto.Secciones.SelectMany(s => s.Rubros).SelectMany(r => r.Cuentas).ToList(), dto.Avisos, "del balance");
    }

    /// <summary>
    /// Los rubros (primer nivel) del código agrupador de una sección. Sin los resultados del capital (304 y 305: ya
    /// van como renglones propios) y, según la entidad, sin el patrimonio (302) o sin capital social y reserva legal.
    /// </summary>
    private static IEnumerable<HojaContable.CuentaDelCatalogo> RubrosDelCatalogo(char digito, bool noLucrativa) =>
        HojaContable.RubrosDelCatalogo().Where(c => c.Codigo[0] == digito && c.Codigo is not ("304" or "305")
            && (noLucrativa ? c.Codigo is not ("301" or "303") : c.Codigo != "302"));

    /// <summary>Agrupa los rubros por su NIF principal (serie C si la hay) con las que también aplican; junta las claves usadas.</summary>
    private static List<NormaDelBalanceDto> PorNorma(IEnumerable<RubroContableDto> rubros, ISet<string> claves, Func<RubroContableDto, string> nifDe)
    {
        var porNorma = new Dictionary<string, NormaDelBalanceDto>(StringComparer.Ordinal);
        foreach (var r in rubros)
        {
            var nombres = string.Join(' ', r.Cuentas.Select(c => c.Nombre).Prepend(r.Nombre));
            var (principal, tambien) = NormasDelBalance.Encuadrar(nifDe(r), nombres);
            if (principal.Length == 0)
            {
                principal = "otras";
            }

            var n = porNorma.TryGetValue(principal, out var x) ? x : porNorma[principal] = new NormaDelBalanceDto
            {
                Clave = principal,
                Nombre = NormasDelBalance.Ficha(principal)?.Nombre is { Length: > 0 } nombre ? nombre
                    : principal == "otras" ? "Sin norma en el código agrupador" : $"NIF {principal}",
            };
            n.Rubros.Add(r);
            n.Saldo = Math.Round(n.Saldo + r.Saldo, 2);
            foreach (var t in tambien.Where(t => !n.TambienAplica.Contains(t)))
            {
                n.TambienAplica.Add(t);
            }

            claves.Add(principal);
            claves.UnionWith(tambien);
        }

        return porNorma.Values.OrderBy(n => NormasDelBalance.Orden(n.Clave)).ToList();
    }

    private static Dictionary<string, FichaNifDto> Fichas(IEnumerable<string> claves) =>
        claves.Select(NormasDelBalance.Ficha).Where(f => f != null).ToDictionary(f => f!.Clave, f => f!, StringComparer.Ordinal);

    /// <summary>La serie E (y la B-16) que le toca por su actividad o régimen, del perfil y de lo que contó en «Mi negocio».</summary>
    private async Task<List<string>> PorActividadAsync(Guid organizacionId)
    {
        var perfil = await _perfiles.GetAsync(organizacionId);
        string? Campo(string c) => perfil.Campos.FirstOrDefault(x => x.Clave == c)?.Valor;
        var acerca = (await _acercaDelNegocio.FirstOrDefaultAsync(t => t.OrganizacionId == organizacionId))?.Texto;
        return NormasDelBalance.PorActividad(Campo(CamposDelPerfil.Regimenes), Campo(CamposDelPerfil.ActividadesEconomicas), Campo(CamposDelPerfil.Giro), acerca);
    }

    public async Task<TipoDeEntidadDto> GetTipoDeEntidadAsync(Guid organizacionId)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        var perfil = await _perfiles.GetAsync(organizacionId);
        var regimenes = (perfil.Campos.FirstOrDefault(x => x.Clave == CamposDelPerfil.Regimenes)?.Valor ?? "").ToLowerInvariant();
        var porRegimen = regimenes.Contains("603") || regimenes.Contains("no lucrativ");
        var porLoQueConto = NormasDelBalance.DiceQueEsNoLucrativa(
            (await _acercaDelNegocio.FirstOrDefaultAsync(t => t.OrganizacionId == organizacionId))?.Texto);
        return new TipoDeEntidadDto
        {
            EsNoLucrativa = porRegimen || porLoQueConto,
            Porque = porRegimen ? "Su régimen es de personas morales con fines no lucrativos (603)."
                : porLoQueConto ? "En «Mi negocio» dice que es una entidad sin fines de lucro."
                : "Ni su régimen ni lo que contó en «Mi negocio» dicen que sea sin fines de lucro.",
        };
    }

    /// <summary>
    /// El catálogo propio: el último que subió; el motor da su cuenta para cada código agrupador y se pone en cada cuenta.
    /// Devuelve de dónde salen los números («propio» con el archivo, o «sat»).
    /// </summary>
    private async Task<(string Catalogo, string? Archivo)> CatalogoPropioAsync(Guid organizacionId, List<SaldoDeCuentaDto> cuentas, List<string> avisos, string de)
    {
        var catalogo = (await _documentos.GetListAsync(d => d.OrganizacionId == organizacionId && d.Tipo == TipoDeDocumento.CatalogoDeCuentas))
            .OrderByDescending(d => d.CreationTime).FirstOrDefault();
        if (catalogo is null || cuentas.Count == 0)
        {
            return ("sat", null);
        }

        try
        {
            var almacen = LazyServiceProvider.LazyGetRequiredService<AlmacenDeDocumentos>();
            var motor = LazyServiceProvider.LazyGetRequiredService<MotorFiscal.IMotorFiscal>();
            var eq = await motor.EquivalenciasDelCatalogoAsync(new MotorFiscal.ArchivoParaElMotor(catalogo.NombreOriginal, await almacen.LeerAsync(catalogo)),
                cuentas.Select(c => c.Clave).Distinct().ToList());
            if (eq.Fuente is null)
            {
                avisos.Add(eq.Aviso ?? "No se pudo leer tu catálogo de cuentas: se usa el código agrupador del SAT.");
                return ("sat", null);
            }

            var porAgrupador = eq.Equivalencias.Where(e => !e.Estado.StartsWith("NUEVA", StringComparison.Ordinal))
                .GroupBy(e => e.Agrupador).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
            foreach (var c in cuentas)
            {
                if (porAgrupador.TryGetValue(c.Clave, out var e))
                {
                    c.CuentaPropia = e.Cuenta;
                    c.NombrePropio = e.Nombre;
                }
            }

            var sinCuenta = cuentas.Count(c => c.CuentaPropia == null);
            if (sinCuenta > 0)
            {
                avisos.Add($"{sinCuenta} cuenta(s) {de} no tienen equivalente en tu catálogo «{eq.Fuente}»: se muestran con el código agrupador del SAT.");
            }

            return ("propio", eq.Fuente);
        }
        catch (MotorFiscal.MotorFiscalNoDisponibleException)
        {
            avisos.Add("No se pudo leer tu catálogo de cuentas ahora: se muestran los números del código agrupador del SAT.");
            return ("sat", null);
        }
    }

    // ------------------------------------------------------------------------------------------- estado de resultados

    public Task<EstadoDeResultadosDto> GetResultadosAsync(Guid organizacionId, int anio, int mes) => ResultadosAsync(organizacionId, anio, mes, comparar: true);

    private async Task<EstadoDeResultadosDto> ResultadosAsync(Guid organizacionId, int anio, int mes, bool comparar)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        Validar(anio, mes);
        var libro = await _hoja.LibroAsync(organizacionId, anio, mes);
        var dto = new EstadoDeResultadosDto { Anio = anio, Mes = mes, HayContabilidad = libro.Meses > 0, MesesConPolizas = libro.Meses };
        dto.Avisos.AddRange(libro.Avisos);
        var apertura = AperturaDelEjercicio(libro, anio);
        if (apertura.Count > 0)
        {
            dto.Avisos.Add($"Los saldos de apertura de {libro.ClaveApertura % 100:00}/{anio} traen ingresos y gastos de los meses anteriores: se suman al acumulado, pero al abrir una cuenta solo ves sus pólizas.");
        }

        var porCuenta = EstadoDeResultados.Calcular(libro.Movimientos.Select(m => (m.Clave, m.M.Cuenta, m.M.Debe, m.M.Haber)), anio, mes,
            apertura.Select(a => (a.Cuenta, a.Deudor, a.Acreedor)));
        var claves = new HashSet<string>(StringComparer.Ordinal) { "A", "B-3" };
        var efecto = new Dictionary<string, (decimal Mes, decimal Acumulado)>(StringComparer.Ordinal);
        var desconocidos = new SortedSet<string>(StringComparer.Ordinal);
        var renglones = new Dictionary<string, RenglonDeResultadosDto>(StringComparer.Ordinal);
        foreach (var r in EstadoDeResultados.Renglones)
        {
            var signo = r.Acreedor ? 1 : -1;
            var rubros = porCuenta.Where(kv => EstadoDeResultados.RenglonDe(HojaContable.Rubro(kv.Key)) == r.Clave)
                .GroupBy(kv => HojaContable.Rubro(kv.Key)).OrderBy(g => g.Key, StringComparer.Ordinal)
                .Select(g =>
                {
                    if (!EstadoDeResultados.Conocido(g.Key))
                    {
                        desconocidos.Add(g.Key);
                    }

                    var cat = HojaContable.DelCatalogo(g.Key);
                    var cuentas = g.Where(kv => kv.Value.Acumulado != 0).OrderBy(kv => kv.Key, StringComparer.Ordinal)
                        .Select(kv => new SaldoDeCuentaDto { Clave = kv.Key, Nombre = HojaContable.DelCatalogo(kv.Key)?.Nombre ?? kv.Key, Saldo = signo * kv.Value.Acumulado })
                        .ToList();
                    return new RubroContableDto
                    {
                        Clave = g.Key, Nombre = cat?.Nombre ?? $"Cuenta {g.Key}", Grupo = cat?.Seccion ?? "", Nif = cat?.Nif ?? "B-3",
                        Saldo = Math.Round(cuentas.Sum(c => c.Saldo), 2), Cuentas = cuentas,
                    };
                })
                .Where(x => x.Cuentas.Count > 0).ToList();
            var delMes = Math.Round(porCuenta.Where(kv => EstadoDeResultados.RenglonDe(HojaContable.Rubro(kv.Key)) == r.Clave).Sum(kv => kv.Value.DelMes), 2);
            var acumulado = Math.Round(rubros.Sum(x => x.Saldo) * signo, 2);
            efecto[r.Clave] = (delMes, acumulado);
            renglones[r.Clave] = new RenglonDeResultadosDto
            {
                Clave = r.Clave, Nombre = r.Nombre, Explicacion = r.Explicacion, Resta = !r.Acreedor,
                DelMes = signo * delMes, Acumulado = signo * acumulado, Normas = PorNorma(rubros, claves, x => x.Nif),
            };
        }

        var acum = EstadoDeResultados.Utilidades(efecto.ToDictionary(kv => kv.Key, kv => kv.Value.Acumulado));
        var delMesN = EstadoDeResultados.Utilidades(efecto.ToDictionary(kv => kv.Key, kv => kv.Value.Mes));
        RenglonDeResultadosDto Nivel(string clave, string nombre, string explicacion, Func<EstadoDeResultados.Niveles, decimal> de) =>
            new() { Clave = clave, Nombre = nombre, Explicacion = explicacion, Nivel = true, DelMes = de(delMesN), Acumulado = de(acum) };
        bool Hay(string r) => renglones[r].Acumulado != 0 || renglones[r].DelMes != 0;
        var lista = new List<RenglonDeResultadosDto> { renglones["ingresos"], renglones["costo"] };
        lista.Add(Nivel("bruta", "Utilidad (pérdida) bruta", "Ventas netas menos su costo. La NIF B-3 deja a tu elección presentarla.", n => n.Bruta));
        lista.Add(renglones["gastos"]);
        if (Hay("otros"))
        {
            lista.Add(renglones["otros"]);
        }

        lista.Add(Nivel("operacion", "Utilidad (pérdida) de operación", "Lo que deja el negocio antes de intereses e impuestos. No lo exige la NIF B-3, pero es lo usual.", n => n.Operacion));
        lista.Add(renglones["rif"]);
        if (Hay("participacion"))
        {
            lista.Add(renglones["participacion"]);
        }

        lista.Add(Nivel("antes", "Utilidad (pérdida) antes de impuestos a la utilidad", "", n => n.AntesDeImpuestos));
        lista.Add(renglones["impuestos"]);
        lista.Add(Nivel("neta", "Utilidad (pérdida) neta", "De operaciones continuas; no hay operaciones discontinuadas registradas.", n => n.Neta));
        lista.Add(Nivel("integral", "Resultado integral", "Utilidad neta más otros resultados integrales (ORI); no hay ORI registrados en las pólizas.", n => n.Neta));
        foreach (var x in lista)
        {
            x.PorcentajeDeVentas = acum.Ventas == 0 ? null : Math.Round(x.Acumulado / acum.Ventas * 100, 1);
        }

        dto.Renglones = lista;
        (dto.VentasNetas, dto.UtilidadBruta, dto.UtilidadDeOperacion, dto.UtilidadAntesDeImpuestos, dto.UtilidadNeta) =
            (acum.Ventas, acum.Bruta, acum.Operacion, acum.AntesDeImpuestos, acum.Neta);
        dto.UtilidadNetaDelMes = delMesN.Neta;
        dto.MargenNeto = acum.Ventas == 0 ? null : Math.Round(acum.Neta / acum.Ventas * 100, 1);

        // Lo que conviene revisar
        if (!dto.HayContabilidad)
        {
            dto.Avisos.Add("Todavía no hay pólizas: el estado de resultados sale en ceros.");
        }

        bool Tiene(string rubro) => porCuenta.Any(kv => HojaContable.Rubro(kv.Key) == rubro && kv.Value.Acumulado != 0);
        if (acum.Ventas > 0 && renglones["costo"].Acumulado == 0)
        {
            dto.Avisos.Add("No hay costo de ventas registrado: si vendes mercancía, falta registrar lo que te costó lo vendido (NIF C-4); si das servicios, puede ser correcto.");
        }

        if (Tiene("502"))
        {
            dto.Avisos.Add("Hay compras (502) en el costo: el costo de ventas es lo que costó lo vendido, no lo comprado. Si llevas inventarios periódicos, se ajusta con el inventario inicial y final (NIF C-4).");
        }

        if (Tiene("607") || Tiene("610"))
        {
            dto.Avisos.Add("La PTU va dentro de los costos y gastos, no en otros gastos (NIF D-3, párrafo 51.3); aquí está en gastos generales. La parte de los trabajadores de producción puede ir al costo de ventas.");
        }

        if (acum.AntesDeImpuestos != 0 && renglones["impuestos"].Acumulado == 0)
        {
            dto.Avisos.Add("No hay impuestos a la utilidad registrados (611): la utilidad neta todavía no descuenta el ISR del ejercicio ni el diferido (NIF D-4).");
        }

        if (desconocidos.Count > 0)
        {
            dto.Avisos.Add($"Cuenta(s) {string.Join(", ", desconocidos)} sin renglón en el código agrupador: se ubicaron por su número (4 ingresos, 5 costo, 6 gastos, 7 otros).");
        }

        dto.PorActividad = await PorActividadAsync(organizacionId);
        if (dto.PorActividad.Contains("B-16"))
        {
            dto.Avisos.Add("Por ser persona moral con fines no lucrativos, la NIF B-16 pide un estado de actividades en lugar del estado de resultados: este sirve de referencia.");
        }

        claves.UnionWith(dto.PorActividad);
        dto.Fichas = Fichas(claves);
        (dto.Catalogo, dto.CatalogoArchivo) = await CatalogoPropioAsync(organizacionId,
            lista.SelectMany(r => r.Normas).SelectMany(n => n.Rubros).SelectMany(r => r.Cuentas).ToList(), dto.Avisos, "del estado de resultados");

        // Comparativo: el mismo periodo del año anterior (NIF B-9 a fechas intermedias)
        if (comparar)
        {
            var p = await ResultadosAsync(organizacionId, anio - 1, mes, comparar: false);
            if (p.HayContabilidad || p.Renglones.Any(x => x.Acumulado != 0))
            {
                (dto.HayAnterior, dto.Anterior, dto.VentasNetasAnterior, dto.UtilidadNetaAnterior) = (true, Periodo(anio - 1, mes), p.VentasNetas, p.UtilidadNeta);
                foreach (var x in dto.Renglones)
                {
                    x.AcumuladoAnterior = p.Renglones.FirstOrDefault(y => y.Clave == x.Clave)?.Acumulado ?? 0;
                }
            }
        }
        return dto;
    }

    // ------------------------------------------------------------------------------------------- flujos de efectivo

    public Task<FlujosDeEfectivoDto> GetFlujosAsync(Guid organizacionId, int anio, int mes) => FlujosAsync(organizacionId, anio, mes, comparar: true);

    private async Task<FlujosDeEfectivoDto> FlujosAsync(Guid organizacionId, int anio, int mes, bool comparar)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        Validar(anio, mes);
        var libro = await _hoja.LibroAsync(organizacionId, anio, mes);
        var corte = anio * 100 + mes;
        // El periodo empieza en enero o, si los saldos de apertura son de después, en su mes (antes no hay pólizas)
        var desde = libro.ClaveApertura is { } ca && ca > anio * 100 + 1 ? ca : anio * 100 + 1;
        var dto = new FlujosDeEfectivoDto { Anio = anio, Mes = mes, HayContabilidad = libro.Meses > 0, Desde = $"{desde / 100}-{desde % 100:00}" };
        dto.Avisos.AddRange(libro.Avisos);
        if (desde > anio * 100 + 1)
        {
            dto.Avisos.Add($"Los saldos de apertura son de {desde % 100:00}/{desde / 100}: el flujo va de ese mes a {mes:00}/{anio}.");
        }

        var polizas = libro.Movimientos.GroupBy(m => m.Poliza).Select(g => new AnalisisDeProveedores.PolizaDelLibro(g.First().Clave, g.Key)).ToList();
        string Nombre(string c) => HojaContable.DelCatalogo(c)?.Nombre ?? HojaContable.DelCatalogo(HojaContable.Rubro(c))?.Nombre ?? "";
        var anual = FlujosDeEfectivo.Calcular(polizas, desde, corte, Nombre);
        var delMes = FlujosDeEfectivo.Calcular(polizas, corte, corte, Nombre);
        dto.EfectivoAlInicio = Math.Round(libro.Apertura.Where(a => FlujosDeEfectivo.EsEfectivo(a.Cuenta)).Sum(a => a.Deudor - a.Acreedor)
                                          + libro.Movimientos.Where(m => m.Clave < desde && FlujosDeEfectivo.EsEfectivo(m.M.Cuenta)).Sum(m => m.M.Debe - m.M.Haber), 2);
        dto.Operacion = anual.Total(FlujosDeEfectivo.Operacion);
        dto.Inversion = anual.Total(FlujosDeEfectivo.Inversion);
        dto.Financiamiento = anual.Total(FlujosDeEfectivo.Financiamiento);
        dto.Excedente = Math.Round(dto.Operacion + dto.Inversion, 2);
        dto.IncrementoNeto = Math.Round(dto.Excedente + dto.Financiamiento, 2);
        dto.EfectivoAlFinal = Math.Round(dto.EfectivoAlInicio + dto.IncrementoNeto, 2);
        dto.IncrementoDelMes = delMes.CambioEnEfectivo;

        static string Explicacion(string a) => a switch
        {
            FlujosDeEfectivo.Operacion => "Lo que genera o consume el negocio en su día a día: cobros a clientes, pagos a proveedores, a empleados e impuestos.",
            FlujosDeEfectivo.Inversion => "Lo que invertiste o recuperaste en activo fijo, intangibles, acciones y préstamos que diste.",
            _ => "Lo que te prestaron o pagaste de préstamos e intereses, lo que aportaron los dueños y lo que se les devolvió o repartió.",
        };
        foreach (var (clave, nombre) in new[] { (FlujosDeEfectivo.Operacion, "Actividades de operación"), (FlujosDeEfectivo.Inversion, "Actividades de inversión"), (FlujosDeEfectivo.Financiamiento, "Actividades de financiamiento") })
        {
            dto.Actividades.Add(new ActividadDeFlujoDto
            {
                Clave = clave, Nombre = nombre, Explicacion = Explicacion(clave), Total = anual.Total(clave), DelMes = delMes.Total(clave),
                Conceptos = anual.Conceptos.Where(c => c.Actividad == clave).Select(c => new ConceptoDelEstadoDeFlujosDto
                {
                    Nombre = c.Nombre, Importe = c.Importe,
                    DelMes = delMes.Conceptos.Where(x => x.Actividad == clave && x.Nombre == c.Nombre).Sum(x => x.Importe),
                    TotalDePolizas = c.Polizas.Count,
                    Polizas = c.Polizas.Take(30).Select(x => new PolizaDeFlujoDto
                    {
                        Fecha = AnalisisDeProveedores.FechaDe(x.Poliza).ToString("yyyy-MM-dd"), Poliza = $"{x.Poliza.Poliza.Tipo} {x.Poliza.Poliza.Numero}",
                        Concepto = x.Poliza.Poliza.Concepto, Importe = x.Importe,
                    }).ToList(),
                }).ToList(),
            });
        }

        dto.Indirecto = anual.Indirecto.Where(r => r.Importe != 0 || r.Nombre.StartsWith("Utilidad", StringComparison.Ordinal))
            .Select(r => new RenglonDeFlujoDto { Nombre = r.Nombre, Importe = r.Importe }).ToList();

        // Lo que conviene revisar
        if (!dto.HayContabilidad)
        {
            dto.Avisos.Add("Todavía no hay pólizas: el flujo de efectivo sale en ceros.");
        }

        if (dto.Operacion < 0)
        {
            dto.Avisos.Add("La operación consumió efectivo en el periodo: el negocio pagó más de lo que cobró en su día a día y lo cubrió con lo que tenía, con inversiones o con financiamiento.");
        }

        if (dto.Excedente < 0 && dto.Financiamiento > 0)
        {
            dto.Avisos.Add("La operación y las inversiones necesitaron más efectivo del que generaron: la diferencia vino de préstamos o de aportaciones (efectivo a obtener de financiamiento, NIF B-2, párrafo 52.3.7).");
        }

        if (dto.EfectivoAlFinal < 0)
        {
            dto.Avisos.Add("Caja y bancos quedan en negativo: falta registrar algún ingreso o los saldos de apertura, o hay un sobregiro.");
        }

        if (polizas.Any(p => p.Clave >= desde && p.Clave <= corte && p.Poliza.Movimientos.Any(m => m.Cuenta.StartsWith("103", StringComparison.Ordinal) || m.Cuenta.StartsWith("104", StringComparison.Ordinal))))
        {
            dto.Avisos.Add("Hay inversiones (103/104) en actividades de inversión: si son a muy corto plazo (hasta tres meses), de alta liquidez y sin riesgo de cambio de valor, son equivalentes de efectivo (NIF C-1) y van junto a caja y bancos.");
        }

        var sinEfectivo = anual.Indirecto.FirstOrDefault(r => r.Nombre.StartsWith("Operaciones sin efectivo", StringComparison.Ordinal)).Importe;
        if (sinEfectivo != 0)
        {
            dto.Avisos.Add("Hubo operaciones de inversión o financiamiento sin efectivo (por ejemplo, activo comprado a crédito): no entran al flujo hasta que se pagan, y se revelan en notas (NIF B-2, párrafos 51.2 y 62.1). Cuando se paga a un acreedor un activo fijo, aquí se ve como pago de operación.");
        }

        if (Math.Abs(anual.CambioEnEfectivo - dto.IncrementoNeto) >= 0.01m)
        {
            dto.Avisos.Add($"El flujo no cuadra con el cambio en caja y bancos por {anual.CambioEnEfectivo - dto.IncrementoNeto:N2}.");
        }

        dto.Fichas = Fichas(["A", "B-2", "C-1"]);
        if (comparar)
        {
            var p = await FlujosAsync(organizacionId, anio - 1, mes, comparar: false);
            if (p.HayContabilidad || p.EfectivoAlFinal != 0)
            {
                dto.HayAnterior = true;
                dto.Anterior = Periodo(anio - 1, mes);
                (dto.EfectivoAlInicioAnterior, dto.ExcedenteAnterior, dto.IncrementoNetoAnterior, dto.EfectivoAlFinalAnterior) =
                    (p.EfectivoAlInicio, p.Excedente, p.IncrementoNeto, p.EfectivoAlFinal);
                foreach (var a in dto.Actividades)
                {
                    var pa = p.Actividades.FirstOrDefault(x => x.Clave == a.Clave);
                    a.TotalAnterior = pa?.Total ?? 0;
                    foreach (var c in a.Conceptos)
                    {
                        c.ImporteAnterior = pa?.Conceptos.FirstOrDefault(x => x.Nombre == c.Nombre)?.Importe ?? 0;
                    }

                    foreach (var pc in pa?.Conceptos.Where(x => a.Conceptos.All(c => c.Nombre != x.Nombre)) ?? [])
                    {
                        a.Conceptos.Add(new ConceptoDelEstadoDeFlujosDto { Nombre = pc.Nombre, ImporteAnterior = pc.Importe });
                    }
                }
            }
        }

        return dto;
    }

    // ------------------------------------------------------------------------------------------- cambios en el capital

    public Task<CambiosEnElCapitalDto> GetCapitalAsync(Guid organizacionId, int anio, int mes) => CapitalAsync(organizacionId, anio, mes, comparar: true);

    private static readonly string[] OrdenDelCapital =
        ["inicial", "ajustes", "inicial_ajustado", "aportaciones", "reembolsos", "dividendos", "capitalizaciones", "reservas", "traspasos", "utilidad", "ori", "resultado_integral", "final"];

    // ------------------------------------------------------------------------------------------- actividades (B-16)

    public Task<EstadoDeActividadesDto> GetActividadesAsync(Guid organizacionId, int anio, int mes) => ActividadesAsync(organizacionId, anio, mes, comparar: true);

    private async Task<EstadoDeActividadesDto> ActividadesAsync(Guid organizacionId, int anio, int mes, bool comparar)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        Validar(anio, mes);
        var libro = await _hoja.LibroAsync(organizacionId, anio, mes);
        var corte = anio * 100 + mes;
        var desde = libro.ClaveApertura is { } ca && ca > anio * 100 + 1 ? ca : anio * 100 + 1;
        var declaradas = await RestriccionesAsync(organizacionId);
        var dto = new EstadoDeActividadesDto
        {
            Anio = anio, Mes = mes, HayContabilidad = libro.Meses > 0, Desde = $"{desde / 100}-{desde % 100:00}", Restricciones = declaradas,
            EsNoLucrativa = (await PorActividadAsync(organizacionId)).Contains("B-16"),
        };
        dto.Avisos.AddRange(libro.Avisos);

        var aperturaDelEjercicio = AperturaDelEjercicio(libro, anio);
        var iniciales = libro.Apertura.Where(a => aperturaDelEjercicio.Count == 0 || !EstadoDeResultados.EsDeResultados(a.Cuenta))
            .Select(a => (a.Cuenta, a.Acreedor - a.Deudor))
            .Concat(libro.Movimientos.Where(m => m.Clave < desde).Select(m => (m.M.Cuenta, m.M.Haber - m.M.Debe)));
        var polizas = libro.Movimientos.GroupBy(m => m.Poliza).Select(g => new AnalisisDeProveedores.PolizaDelLibro(g.First().Clave, g.Key)).ToList();
        static bool EsIngreso(string c) =>
            HojaContable.DelCatalogo(HojaContable.Rubro(c))?.Naturaleza is { } n ? n == "A" : c[0] == '4';
        var r = EstadoDeActividades.Calcular(iniciales, aperturaDelEjercicio.Select(a => (a.Cuenta, a.Acreedor - a.Deudor)), polizas, desde, corte,
            new EstadoDeActividades.Restricciones(declaradas.Temporales, declaradas.Permanentes, declaradas.DeProgramas), NombreDeCuenta, EsIngreso);
        dto.PorFuncion = r.PorFuncion;

        // En cada sección: ingresos, aportaciones, reclasificaciones, costos y gastos y otras disminuciones (52.12 a 52.14)
        static int Orden(EstadoDeActividades.Movimiento m) => m.Renglon switch
        {
            EstadoDeActividades.Donativos => 0,
            _ when m.Clase == "ingreso" => 1,
            EstadoDeActividades.Aportaciones => 2,
            EstadoDeActividades.Reclasificaciones => 3,
            EstadoDeActividades.Programas => 4,
            EstadoDeActividades.Apoyo => 5,
            _ when m.Clase == "gasto" => 6,
            _ => 7,
        };
        foreach (var (clave, nombre, explicacion) in EstadoDeActividades.Tipos)
        {
            var cambio = r.CambioNeto(clave);
            var seccion = new SeccionDeActividadesDto
            {
                Clave = clave, Nombre = nombre, Explicacion = explicacion, CambioNeto = cambio,
                NombreDelCambio = $"{(cambio < 0 ? "Disminución" : "Incremento")} en el {nombre.ToLowerInvariant()}",
                PatrimonioAlInicio = r.Inicial[clave], PatrimonioAlFinal = r.Final(clave),
            };
            foreach (var g in r.Movimientos.Where(m => m.Tipo == clave).GroupBy(m => m.Renglon).OrderBy(g => Orden(g.First())).ThenBy(g => g.Key))
            {
                var importe = Math.Round(g.Sum(m => m.Importe), 2);
                if (importe == 0 && g.First().Clase != "reclasificacion")
                {
                    continue;
                }

                var deLaPoliza = g.Where(m => m.Poliza != null).GroupBy(m => m.Poliza!)
                    .Select(x => (P: x.Key, Importe: Math.Round(x.Sum(m => m.Importe), 2))).OrderByDescending(x => AnalisisDeProveedores.FechaDe(x.P)).ToList();
                seccion.Renglones.Add(new RenglonDeActividadesDto
                {
                    Clave = g.Key, Nombre = g.First().Nombre, Clase = g.First().Clase, Importe = importe, TotalDePolizas = deLaPoliza.Count,
                    Polizas = deLaPoliza.Take(30).Select(x => new PolizaDeFlujoDto
                    {
                        Fecha = AnalisisDeProveedores.FechaDe(x.P).ToString("yyyy-MM-dd"), Poliza = $"{x.P.Poliza.Tipo} {x.P.Poliza.Numero}",
                        Concepto = x.P.Poliza.Concepto, Importe = x.Importe,
                    }).ToList(),
                });
            }

            dto.Secciones.Add(seccion);
        }

        dto.CambioNetoTotal = r.CambioNetoTotal;
        dto.PatrimonioAlInicio = r.AlInicio;
        dto.PatrimonioAlFinal = r.AlFinal;
        static bool DePatrimonio(string c) => c.Length > 0 && "34567".Contains(c[0]);
        dto.PatrimonioDelBalance = Math.Round(libro.Apertura.Where(a => DePatrimonio(a.Cuenta)).Sum(a => a.Acreedor - a.Deudor)
                                              + libro.Movimientos.Where(m => m.Clave <= corte && DePatrimonio(m.M.Cuenta)).Sum(m => m.M.Haber - m.M.Debe), 2);

        if (!dto.EsNoLucrativa)
        {
            dto.Avisos.Add("El perfil no dice que sea persona moral con fines no lucrativos: este estado es de la NIF B-16; un negocio lucrativo presenta el estado de resultado integral y el de cambios en el capital.");
        }

        if (!dto.HayContabilidad)
        {
            dto.Avisos.Add("Todavía no hay pólizas: el estado solo trae los saldos de apertura.");
        }

        if (declaradas.Temporales.Count == 0 && declaradas.Permanentes.Count == 0)
        {
            dto.Avisos.Add("Todo va al patrimonio no restringido porque no se ha dicho qué cuentas tienen restricciones de los donantes. Si hay donativos con un plazo o un propósito fijado por el donante (temporal) o que no se pueden gastar nunca (permanente), indica sus cuentas (NIF B-16, párrafos 51.6 y 52.7).");
        }

        if (!r.PorFuncion)
        {
            dto.Avisos.Add("Los gastos van por naturaleza (su cuenta). La NIF B-16 recomienda presentarlos por función: servicios por programas y actividades de apoyo (párrafo 52.17); di qué cuentas son de programas.");
        }

        if (r.HuboCierre)
        {
            dto.Avisos.Add("Hay una póliza que traspasó ingresos y gastos al patrimonio (cierre): no cambia el patrimonio y no se cuenta aquí.");
        }

        if (Math.Abs(dto.PatrimonioAlFinal - dto.PatrimonioDelBalance) >= 0.01m)
        {
            dto.Avisos.Add($"El patrimonio al final no cuadra con el del estado de situación financiera por {dto.PatrimonioAlFinal - dto.PatrimonioDelBalance:N2}.");
        }

        if (dto.Secciones.Any(s => s.PatrimonioAlFinal < 0 && s.Clave != EstadoDeActividades.NoRestringido))
        {
            dto.Avisos.Add("Un patrimonio restringido quedó negativo: se gastó más de lo donado con esa restricción, o falta reclasificar lo liberado (52.9).");
        }

        dto.Fichas = Fichas(["A", "B-16", "E-2"]);

        // Comparativo: los mismos meses del año anterior (NIF B-9, párrafo 54.1 b iii), con las restricciones de hoy
        if (comparar)
        {
            var p = await ActividadesAsync(organizacionId, anio - 1, mes, comparar: false);
            if (p.HayContabilidad || p.Secciones.Any(s => s.Renglones.Count > 0))
            {
                (dto.HayAnterior, dto.Anterior, dto.CambioNetoTotalAnterior, dto.PatrimonioAlFinalAnterior) = (true, Periodo(anio - 1, mes), p.CambioNetoTotal, p.PatrimonioAlFinal);
                foreach (var s in dto.Secciones)
                {
                    var ps = p.Secciones.First(x => x.Clave == s.Clave);
                    (s.CambioNetoAnterior, s.PatrimonioAlFinalAnterior) = (ps.CambioNeto, ps.PatrimonioAlFinal);
                    foreach (var rr in s.Renglones)
                    {
                        rr.ImporteAnterior = ps.Renglones.FirstOrDefault(y => y.Clave == rr.Clave)?.Importe ?? 0;
                    }

                    // Lo que hubo el año anterior y este no, en cero
                    s.Renglones.AddRange(ps.Renglones.Where(y => s.Renglones.All(r => r.Clave != y.Clave))
                        .Select(y => new RenglonDeActividadesDto { Clave = y.Clave, Nombre = y.Nombre, Clase = y.Clase, ImporteAnterior = y.Importe }));
                    static int Lugar(RenglonDeActividadesDto r) => r.Clase switch
                    {
                        "ingreso" => r.Clave == EstadoDeActividades.Donativos ? 0 : 1,
                        "patrimonio" => r.Clave == EstadoDeActividades.Aportaciones ? 2 : 5,
                        "reclasificacion" => 3,
                        _ => 4,
                    };
                    s.Renglones = s.Renglones.OrderBy(Lugar).ToList();         // OrderBy es estable: dentro de cada clase, como venían
                }

                if (dto.Restricciones.Temporales.Count + dto.Restricciones.Permanentes.Count + dto.Restricciones.DeProgramas.Count > 0)
                {
                    dto.Avisos.Add($"El comparativo de {dto.Anterior} usa las mismas restricciones y gastos de programas de hoy; si cambiaron, revisa sus cifras.");
                }
            }
        }

        return dto;
    }

    public async Task<RestriccionesDelPatrimonioDto> GuardarRestriccionesAsync(Guid organizacionId, RestriccionesDelPatrimonioDto entrada)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Subir);
        var limpia = LimpiarRestricciones(entrada);
        var existente = await _restricciones.FirstOrDefaultAsync(d => d.OrganizacionId == organizacionId);
        var json = System.Text.Json.JsonSerializer.Serialize(limpia);
        if (existente is null)
        {
            var nueva = new RestriccionesDelPatrimonio(GuidGenerator.Create(), organizacionId);
            nueva.Cambiar(json);
            await _restricciones.InsertAsync(nueva, autoSave: true);
        }
        else
        {
            existente.Cambiar(json);
            await _restricciones.UpdateAsync(existente, autoSave: true);
        }

        return limpia;
    }

    private async Task<RestriccionesDelPatrimonioDto> RestriccionesAsync(Guid organizacionId)
    {
        var d = await _restricciones.FirstOrDefaultAsync(x => x.OrganizacionId == organizacionId);
        return d is null ? new RestriccionesDelPatrimonioDto()
            : System.Text.Json.JsonSerializer.Deserialize<RestriccionesDelPatrimonioDto>(d.Datos) ?? new RestriccionesDelPatrimonioDto();
    }

    /// <summary>Cuentas con formato (3 a 7 para restricciones; 5 a 7 para programas), sin repetir, y una cuenta no puede ser temporal y permanente.</summary>
    public static RestriccionesDelPatrimonioDto LimpiarRestricciones(RestriccionesDelPatrimonioDto e)
    {
        List<string> Cuentas(IEnumerable<string>? lista, string primeros, string que)
        {
            var r = (lista ?? []).Select(c => (c ?? "").Trim()).Where(c => c.Length > 0).Distinct().ToList();
            if (r.Count > 50)
            {
                throw new UserFriendlyException($"Son demasiadas cuentas {que}.");
            }

            var mala = r.FirstOrDefault(c => !FormatoDeCuenta.IsMatch(c) || !primeros.Contains(c[0]));
            return mala is null ? r : throw new UserFriendlyException($"«{mala}» no es una cuenta válida {que}.");
        }

        var temporales = Cuentas(e.Temporales, "34567", "de patrimonio restringido temporalmente");
        var permanentes = Cuentas(e.Permanentes, "34567", "de patrimonio restringido permanentemente");
        if (temporales.Intersect(permanentes).FirstOrDefault() is { } doble)
        {
            throw new UserFriendlyException($"La cuenta {doble} no puede ser restringida temporal y permanentemente a la vez.");
        }

        var nota = string.IsNullOrWhiteSpace(e.Nota) ? null : e.Nota.Trim().Length > 500 ? e.Nota.Trim()[..500] : e.Nota.Trim();
        return new RestriccionesDelPatrimonioDto { Temporales = temporales, Permanentes = permanentes, DeProgramas = Cuentas(e.DeProgramas, "567", "de gastos de programas"), Nota = nota };
    }

    // ------------------------------------------------------------------------------------------- notas

    public async Task<NotasDto> GetNotasAsync(Guid organizacionId, int anio, int mes) => (await EstadosAsync(organizacionId, anio, mes)).Notas;

    private async Task<(BalanceGeneralDto Balance, EstadoDeResultadosDto Resultados, FlujosDeEfectivoDto Flujos, CambiosEnElCapitalDto Capital, NotasDto Notas,
        EstadoDeActividadesDto? Actividades)> EstadosAsync(Guid organizacionId, int anio, int mes)
    {
        var balance = await GetBalanceAsync(organizacionId, anio, mes);
        var resultados = await GetResultadosAsync(organizacionId, anio, mes);
        var flujos = await GetFlujosAsync(organizacionId, anio, mes);
        var capital = await GetCapitalAsync(organizacionId, anio, mes);
        var textos = await _textos.GetListAsync(t => t.OrganizacionId == organizacionId && t.Anio <= anio);
        // Una no lucrativa presenta el estado de actividades en lugar del de resultados y del de cambios en el capital (NIF B-16, párrafo 32.1)
        var actividades = balance.PorActividad.Contains("B-16") ? await GetActividadesAsync(organizacionId, anio, mes) : null;
        var notas = NotasDeLosEstados.Armar(balance, resultados, flujos, capital, textos.Select(t => new NotasDeLosEstados.TextoGuardado(t.Clave, t.Anio, t.Texto)), actividades);
        return (balance, resultados, flujos, capital, notas, actividades);
    }

    public async Task<Volo.Abp.Content.IRemoteStreamContent> GetPaqueteAsync(Guid organizacionId, int anio, int mes, string formato)
    {
        var f = Exportaciones.ArchivoDesdeTexto.Formato(formato) is { } x && x is Exportaciones.FormatoDeArchivo.Pdf or Exportaciones.FormatoDeArchivo.Word
            ? x
            : throw new UserFriendlyException("Formato: pdf o word.");
        var (b, e, fl, k, n, a) = await EstadosAsync(organizacionId, anio, mes);   // exige Ver: lo ajeno no existe
        var negocio = (await _organizaciones.GetAsync(organizacionId)).Nombre;
        var archivo = Exportaciones.ArchivoDesdeTexto.Generar(f, $"Estados financieros {negocio} {anio}-{mes:00}",
            PaqueteDeEstados.Texto(negocio, b, e, fl, k, n, a), maxCaracteres: PaqueteDeEstados.MaxCaracteres);
        return new Volo.Abp.Content.RemoteStreamContent(new System.IO.MemoryStream(archivo.Contenido), archivo.Nombre, archivo.TipoMime);
    }

    private static readonly System.Text.RegularExpressions.Regex FormatoDeClaveDeNota = new(@"^[A-Za-z0-9]+(-[A-Za-z0-9]+)*$");

    public async Task<PendienteDeNotaDto> GuardarTextoDeNotaAsync(Guid organizacionId, TextoDeNotaDto entrada)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Subir);
        Validar(entrada.Anio, 1);
        var clave = (entrada.Clave ?? "").Trim();
        if (clave.Length > TextoDeNota.MaxClaveLength || !FormatoDeClaveDeNota.IsMatch(clave))
        {
            throw new UserFriendlyException("No reconozco ese punto de las notas.");
        }

        var texto = (entrada.Texto ?? "").Trim();
        if (texto.Length > TextoDeNota.MaxTextoLength)
        {
            throw new UserFriendlyException($"El texto es muy largo: máximo {TextoDeNota.MaxTextoLength} caracteres.");
        }

        var existente = await _textos.FirstOrDefaultAsync(t => t.OrganizacionId == organizacionId && t.Anio == entrada.Anio && t.Clave == clave);
        if (texto.Length == 0)
        {
            if (existente is not null)
            {
                await _textos.DeleteAsync(existente, autoSave: true);
            }
        }
        else if (existente is null)
        {
            var nuevo = new TextoDeNota(GuidGenerator.Create(), organizacionId, entrada.Anio, clave);
            nuevo.Cambiar(texto);
            await _textos.InsertAsync(nuevo, autoSave: true);
        }
        else
        {
            existente.Cambiar(texto);
            await _textos.UpdateAsync(existente, autoSave: true);
        }

        return new PendienteDeNotaDto { Clave = clave, Texto = texto.Length == 0 ? null : texto };
    }

    private async Task<CambiosEnElCapitalDto> CapitalAsync(Guid organizacionId, int anio, int mes, bool comparar)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        Validar(anio, mes);
        var libro = await _hoja.LibroAsync(organizacionId, anio, mes);
        var corte = anio * 100 + mes;
        // El periodo, como el del flujo: de enero o, si los saldos de apertura son de después, de su mes
        var desde = libro.ClaveApertura is { } ca && ca > anio * 100 + 1 ? ca : anio * 100 + 1;
        var dto = new CambiosEnElCapitalDto { Anio = anio, Mes = mes, HayContabilidad = libro.Meses > 0, Desde = $"{desde / 100}-{desde % 100:00}" };
        dto.Avisos.AddRange(libro.Avisos);

        // Con apertura a mitad del año, sus ingresos y gastos son del ejercicio: van a la utilidad, no al saldo inicial
        var aperturaDelEjercicio = AperturaDelEjercicio(libro, anio);
        var iniciales = libro.Apertura.Where(a => aperturaDelEjercicio.Count == 0 || !EstadoDeResultados.EsDeResultados(a.Cuenta))
            .Select(a => (a.Cuenta, a.Acreedor - a.Deudor))
            .Concat(libro.Movimientos.Where(m => m.Clave < desde).Select(m => (m.M.Cuenta, m.M.Haber - m.M.Debe)));
        var polizas = libro.Movimientos.GroupBy(m => m.Poliza).Select(g => new AnalisisDeProveedores.PolizaDelLibro(g.First().Clave, g.Key)).ToList();
        var r = CambiosEnElCapital.Calcular(iniciales, Math.Round(aperturaDelEjercicio.Sum(a => a.Acreedor - a.Deudor), 2), polizas, desde, corte);

        bool Mueve(string col) => r.Inicial[col] != 0 || r.Final(col) != 0 || r.Movimientos.Any(m => m.Columna == col && m.Importe != 0);
        var columnas = CambiosEnElCapital.Columnas.Where(c => c.Clave == CambiosEnElCapital.Resultados || Mueve(c.Clave)).ToList();
        dto.Columnas = columnas.Select(c => new ColumnaDeCapitalDto { Clave = c.Clave, Nombre = c.Nombre, Grupo = c.Grupo, Explicacion = c.Explicacion }).ToList();

        void Renglon(string clave, string nombre, string seccion, string explicacion, Func<string, decimal> importe, bool nivel = false,
            IEnumerable<CambiosEnElCapital.Movimiento>? movimientos = null)
        {
            var importes = columnas.Select(c => importe(c.Clave)).ToList();
            var deLaPoliza = (movimientos ?? Enumerable.Empty<CambiosEnElCapital.Movimiento>()).Where(m => m.Poliza != null).GroupBy(m => m.Poliza!)
                .Select(g =>
                {
                    var neto = g.Sum(m => m.Importe);
                    return (P: g.Key, Importe: Math.Round(neto != 0 ? neto : g.Where(m => m.Importe > 0).Sum(m => m.Importe), 2));
                })
                .OrderByDescending(x => AnalisisDeProveedores.FechaDe(x.P)).ToList();
            dto.Renglones.Add(new RenglonDeCapitalDto
            {
                Clave = clave, Nombre = nombre, Seccion = seccion, Explicacion = explicacion, Nivel = nivel,
                Importes = importes, Total = Math.Round(importes.Sum(), 2), TotalDePolizas = deLaPoliza.Count,
                Polizas = deLaPoliza.Take(30).Select(x => new PolizaDeFlujoDto
                {
                    Fecha = AnalisisDeProveedores.FechaDe(x.P).ToString("yyyy-MM-dd"), Poliza = $"{x.P.Poliza.Tipo} {x.P.Poliza.Numero}",
                    Concepto = x.P.Poliza.Concepto, Importe = x.Importe,
                }).ToList(),
            });
        }

        List<CambiosEnElCapital.Movimiento> De(string renglon) => r.Movimientos.Where(m => m.Renglon == renglon).ToList();
        void Movimientos(string renglon, string nombre, string seccion, string explicacion)
        {
            if (r.Movimientos.Any(m => m.Renglon == renglon && m.Importe != 0))
            {
                Renglon(renglon, nombre, seccion, explicacion, c => r.Total(renglon, c), movimientos: De(renglon));
            }
        }

        // NIF B-4, párrafo 52.1.1: en este orden
        Renglon("inicial", $"Saldos al {(desde % 100 == 1 ? "1 de enero" : $"inicio de {desde % 100:00}/{desde / 100}")}", "saldo",
            "Con lo que empezó cada rubro del capital: los saldos de apertura y lo registrado antes del periodo (52.2.1).", c => r.Inicial[c], nivel: true);
        var hayAjustes = r.Movimientos.Any(m => m.Renglon == CambiosEnElCapital.Ajustes && m.Importe != 0);
        if (hayAjustes)
        {
            Movimientos(CambiosEnElCapital.Ajustes, "Ajustes por cambios contables y correcciones de errores", "ajustes",
                "Pólizas que tocan resultados de años anteriores contra cuentas de balance: la NIF B-1 los aplica en forma retrospectiva, justo después de los saldos iniciales (52.3.3).");
            Renglon("inicial_ajustado", "Saldos iniciales ajustados", "saldo", "Los saldos iniciales más los ajustes retrospectivos (52.4.1).",
                c => Math.Round(r.Inicial[c] + r.Total(CambiosEnElCapital.Ajustes, c), 2), nivel: true);
        }

        Movimientos(CambiosEnElCapital.AportacionesDeCapital, "Aportaciones de capital", "propietarios", "Lo que los dueños entregaron al negocio y aumenta su inversión (52.5.3 a).");
        Movimientos(CambiosEnElCapital.Reembolsos, "Reembolsos de capital", "propietarios", "Lo que el negocio devolvió a los dueños de sus aportaciones (52.5.3 b).");
        Movimientos(CambiosEnElCapital.Dividendos, "Dividendos decretados", "propietarios", "Utilidades repartidas a los dueños, pagadas o por pagar (52.5.3 c).");
        Movimientos(CambiosEnElCapital.Capitalizaciones, "Capitalizaciones", "propietarios", "Traspasos al capital social de la prima o de utilidades (dividendos en acciones): no cambian el total (52.5.3 d).");
        Movimientos(CambiosEnElCapital.MovimientosDeReservas, "Movimientos de reservas", "reservas", "Utilidades que se separan o se liberan de las reservas de capital, como la reserva legal (52.6).");
        Movimientos(CambiosEnElCapital.Traspasos, "Traspasos entre rubros del capital", "reservas", "Pólizas que pasan importes de un rubro del capital a otro sin cambiar el total.");
        Renglon(CambiosEnElCapital.Utilidad, "Utilidad (pérdida) neta", "integral", "La del estado de resultados del periodo: ingresos menos costos, gastos e impuestos (52.7.1 a).",
            c => r.Total(CambiosEnElCapital.Utilidad, c));
        Movimientos(CambiosEnElCapital.OtrosResultados, "Otros resultados integrales", "integral", "Resultados devengados pendientes de realizarse, netos de impuestos y PTU (52.7.1 b y 52.7.2).");
        Renglon("resultado_integral", "Resultado integral", "integral", "En un solo renglón: la utilidad neta más los otros resultados integrales (52.7.1).",
            c => Math.Round(r.Total(CambiosEnElCapital.Utilidad, c) + r.Total(CambiosEnElCapital.OtrosResultados, c), 2), nivel: true);
        Renglon("final", $"Saldos al cierre de {mes:00}/{anio}", "saldo", "Los saldos iniciales ajustados más los movimientos de propietarios, de reservas y el resultado integral (52.8.1).",
            r.Final, nivel: true);

        dto.CapitalAlInicio = r.CapitalAlInicio;
        dto.MovimientosDePropietarios = Math.Round(CambiosEnElCapital.DePropietarios.Sum(x => r.Total(x)), 2);
        dto.ResultadoIntegral = Math.Round(CambiosEnElCapital.DelResultadoIntegral.Sum(x => r.Total(x)), 2);
        dto.CapitalAlFinal = r.CapitalAlFinal;
        // El capital del balance: cuentas 3 más los ingresos y gastos todavía no traspasados
        static bool DeCapital(string c) => c.Length > 0 && "34567".Contains(c[0]);
        dto.CapitalDelBalance = Math.Round(libro.Apertura.Where(a => DeCapital(a.Cuenta)).Sum(a => a.Acreedor - a.Deudor)
                                           + libro.Movimientos.Where(m => m.Clave <= corte && DeCapital(m.M.Cuenta)).Sum(m => m.M.Haber - m.M.Debe), 2);

        // Lo que conviene revisar
        if (!dto.HayContabilidad)
        {
            dto.Avisos.Add("Todavía no hay pólizas: el estado solo trae los saldos de apertura.");
        }

        if (desde > anio * 100 + 1)
        {
            dto.Avisos.Add($"Los saldos de apertura son de {desde % 100:00}/{desde / 100}: el estado va de ese mes a {mes:00}/{anio}, y la utilidad trae lo de enero a la apertura.");
        }

        if (hayAjustes)
        {
            dto.Avisos.Add("Hay pólizas que mueven resultados de años anteriores contra cuentas de balance. Si corrigen errores o aplican un cambio contable, la NIF B-1 los aplica en forma retrospectiva y se presentan por separado (NIF B-4, párrafos 52.3.3 y 52.3.4); si son otra cosa, revisa la cuenta.");
        }

        if (r.HuboCierre)
        {
            dto.Avisos.Add("Una póliza traspasó ingresos y gastos al capital (póliza de cierre). Aquí la utilidad cuenta una sola vez, pero el estado de resultados del mismo periodo deja de verla.");
        }

        if (r.Total(CambiosEnElCapital.Dividendos) != 0)
        {
            dto.Avisos.Add("Se decretaron dividendos: en notas se revela su importe por cada clase de acciones (NIF B-4, párrafo 61.1).");
        }

        if (Mueve(CambiosEnElCapital.Aportaciones))
        {
            dto.Avisos.Add("Las aportaciones para futuros aumentos de capital solo son capital si la asamblea acordó capitalizarlas sin poder devolverlas antes, con un número fijo de acciones, sin rendimiento fijo y en la moneda funcional; si no, son pasivo (NIF C-11, párrafo 42.4.1).");
        }

        var social = r.Final(CambiosEnElCapital.CapitalSocial);
        var utilidad = r.Total(CambiosEnElCapital.Utilidad);
        if (social > 0 && utilidad > 0 && r.Final(CambiosEnElCapital.Reservas) < social / 5 && r.Total(CambiosEnElCapital.MovimientosDeReservas) == 0)
        {
            dto.Avisos.Add("Si es sociedad mercantil (salvo la S.A.S.), de la utilidad neta de cada año se separa al menos el 5 % para la reserva legal, hasta que llegue a la quinta parte del capital social (LGSM, artículo 20). Se registra al aprobar los resultados del ejercicio.");
        }

        var resultados = r.Final(CambiosEnElCapital.Resultados);
        if (social > 0 && resultados < 0 && -resultados >= social * 2 / 3)
        {
            dto.Avisos.Add("Las pérdidas acumuladas ya llegan a dos terceras partes del capital social: en una sociedad mercantil es causa de disolución (LGSM, artículo 229, fracción V), salvo que los socios aporten o reduzcan el capital. Conviene revisarlo con su abogado.");
        }

        if (dto.CapitalAlFinal < 0)
        {
            dto.Avisos.Add("El capital es negativo: el negocio debe más de lo que tiene.");
        }

        var porActividad = await PorActividadAsync(organizacionId);
        if (porActividad.Contains("B-16"))
        {
            dto.Avisos.Add("Las personas morales con fines no lucrativos no emiten este estado: el cambio en su patrimonio va en el estado de actividades (NIF B-4, párrafo 20.2, y NIF B-16). Este sirve de referencia.");
        }

        if (Math.Abs(dto.CapitalAlFinal - dto.CapitalDelBalance) >= 0.01m)
        {
            dto.Avisos.Add($"Los saldos finales no cuadran con el capital del balance por {dto.CapitalAlFinal - dto.CapitalDelBalance:N2}.");
        }

        dto.Fichas = Fichas(["A", "B-4", "C-11"]);
        // Comparativo: el mismo periodo del año anterior (NIF B-4, párrafo 53.2)
        if (comparar)
        {
            var p = await CapitalAsync(organizacionId, anio - 1, mes, comparar: false);
            if (p.HayContabilidad || p.CapitalAlFinal != 0)
            {
                (dto.HayAnterior, dto.Anterior) = (true, Periodo(anio - 1, mes));
                foreach (var x in dto.Renglones)
                {
                    x.TotalAnterior = p.Renglones.FirstOrDefault(y => y.Clave == x.Clave)?.Total ?? 0;
                }

                foreach (var pr in p.Renglones.Where(y => dto.Renglones.All(x => x.Clave != y.Clave)))
                {
                    dto.Renglones.Add(new RenglonDeCapitalDto
                    {
                        Clave = pr.Clave, Nombre = pr.Nombre, Seccion = pr.Seccion, Explicacion = pr.Explicacion, Nivel = pr.Nivel,
                        Importes = dto.Columnas.Select(_ => 0m).ToList(), TotalAnterior = pr.Total,
                    });
                }

                dto.Renglones = dto.Renglones.OrderBy(x => Array.IndexOf(OrdenDelCapital, x.Clave)).ToList();
            }
        }

        return dto;
    }

    /// <summary>
    /// Los saldos de apertura de cuentas de resultados que son del mismo ejercicio: cuando la apertura es a mitad del año,
    /// traen lo de enero a su mes. Con apertura en enero (o de otro año) son de años anteriores.
    /// </summary>
    private static List<MotorFiscal.SaldoDeApertura> AperturaDelEjercicio(HojaContable.Libro libro, int anio) =>
        libro.ClaveApertura is { } ca && ca / 100 == anio && ca % 100 > 1
            ? libro.Apertura.Where(a => EstadoDeResultados.EsDeResultados(a.Cuenta)).ToList()
            : [];

    // ------------------------------------------------------------------------------------------- proveedores

    public async Task<ProveedoresDto> GetProveedoresAsync(Guid organizacionId, int anio, int mes)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        Validar(anio, mes);
        var (libro, calculos) = await CalcularAsync(organizacionId, anio, mes);
        var total = calculos.Values.Sum(c => c.ComprasDelAnio);
        var dto = new ProveedoresDto
        {
            Anio = anio, Mes = mes, HayContabilidad = libro.Meses > 0, ComprasDelAnio = Math.Round(total, 2),
            SaldoTotal = Math.Round(calculos.Values.Sum(c => c.Saldo), 2), Lista69B = Lista(),
            Proveedores = calculos.Values.Select(c => Resumen(new ProveedorResumenDto(), c, total))
                .OrderByDescending(p => p.ComprasDelAnio).ThenByDescending(p => p.Saldo).ToList(),
        };
        dto.Avisos.AddRange(libro.Avisos);
        dto.Dependencia = Dependencia(dto.Proveedores.Select(p => (p.Rfc, p.Nombre, p.ComprasDelAnio)), (rfc, clase) =>
            dto.Proveedores.Where(p => p.Rfc == rfc).ToList().ForEach(p => p.Clase = clase));
        dto.PosiblesDuplicados = await PosiblesDuplicadosAsync(organizacionId, anio, mes);
        dto.Recurrentes = await RecurrentesAsync(organizacionId, anio, mes);
        if (dto.Recurrentes.Count > 0)
        {
            dto.Avisos.Add($"Pagas cada mes casi lo mismo a {dto.Recurrentes.Count} proveedor(es), unos {dto.Recurrentes.Sum(r => r.ImporteTipico) * 12:C0} al año sin impuestos: conviene tener su contrato por escrito (precio, plazo, aumentos y penas).");
        }

        if (dto.PosiblesDuplicados.Count > 0)
        {
            dto.Avisos.Add($"Hay {dto.PosiblesDuplicados.Count} par(es) de facturas del mismo proveedor, por el mismo importe y a pocos días: revisa que no se paguen ni se deduzcan dos veces (puede ser una compra que sí se repitió).");
        }

        if (dto.Dependencia is { Principal: > AnalisisDeConcentracion.PrincipalQueAlerta } d)
        {
            dto.Avisos.Add($"El {d.Principal:N1} % de tus compras del año es con {d.PrincipalNombre}: si te falla, sube precios o te cambia condiciones, te pega directo. Conviene tener al menos un proveedor alterno probado.");
        }

        if (!_lista.Disponible)
        {
            dto.Avisos.Add("La lista 69-B del SAT todavía no se ha bajado en el servidor: no se revisó el riesgo de los proveedores.");
        }

        return dto;
    }

    public async Task<FichaDeProveedorDto> GetProveedorAsync(Guid organizacionId, int anio, int mes, string rfc)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        Validar(anio, mes);
        rfc = (rfc ?? "").Trim().ToUpperInvariant();
        var (libro, calculos) = await CalcularAsync(organizacionId, anio, mes);
        if (!calculos.TryGetValue(rfc, out var c))
        {
            throw new EntityNotFoundException(typeof(FichaDeProveedorDto), rfc);
        }

        var total = calculos.Values.Sum(x => x.ComprasDelAnio);
        var dto = Resumen(new FichaDeProveedorDto { Anio = anio, Mes = mes }, c, total);
        var orden = calculos.Values.OrderByDescending(x => x.ComprasDelAnio).Select(x => x.Rfc).ToList();
        dto.Lugar = orden.IndexOf(rfc) + 1;
        dto.DeCuantos = orden.Count;
        dto.ComprasACredito = Math.Round(c.ACreditoDelAnio, 2);
        dto.ComprasDeContado = Math.Round(c.DeContadoDelAnio, 2);
        dto.PagadoEnElAnio = Math.Round(c.PagadoEnElAnio, 2);
        dto.Lista69B = Lista();
        if (dto.Situacion69B is { } s)
        {
            dto.Explicacion69B = ListaSat69B.Significado(s).Explicacion;
        }

        dto.Antiguedad = AnalisisDeProveedores.Antiguedad(c, anio, mes).Select(t => new TramoDeAntiguedadDto { Tramo = t.Tramo, Importe = t.Importe }).ToList();
        dto.PorMes = c.PorMes.Select(kv => new ComprasDelMesDto
        {
            Periodo = $"{kv.Key / 100}-{kv.Key % 100:00}", Compras = Math.Round(kv.Value.Compras, 2), Pagos = Math.Round(kv.Value.Pagos, 2),
        }).ToList();
        var comprado = c.PorTipo.Values.Sum();
        dto.Clasificacion = c.PorTipo.OrderByDescending(kv => kv.Value).Select(kv => new ClasificacionDeCompraDto
        {
            Tipo = kv.Key, Nombre = AnalisisDeProveedores.Tipos[kv.Key].Nombre, Explicacion = AnalisisDeProveedores.Tipos[kv.Key].Explicacion,
            Importe = Math.Round(kv.Value, 2), Porcentaje = comprado == 0 ? 0 : Math.Round(kv.Value / comprado * 100, 1),
            Cuentas = c.CuentasPorTipo[kv.Key].OrderBy(x => x, StringComparer.Ordinal)
                .Select(x => $"{x} {HojaContable.DelCatalogo(x)?.Nombre ?? HojaContable.DelCatalogo(HojaContable.Rubro(x))?.Nombre}".Trim()).ToList(),
        }).ToList();

        var recientes = c.Operaciones.OrderByDescending(o => o.Fecha).ThenByDescending(o => o.P.Poliza.Numero).ToList();
        dto.OperacionesRecortadas = recientes.Count > MaxOperaciones;
        recientes = recientes.Take(MaxOperaciones).ToList();
        var uuids = recientes.Select(o => o.P.Poliza.Uuid?.ToUpperInvariant()).Where(u => !string.IsNullOrEmpty(u)).Distinct().ToList();
        var docs = uuids.Count == 0
            ? []
            : await _ejecutor.ToListAsync((await _documentos.GetQueryableAsync())
                .Where(d => d.OrganizacionId == organizacionId && d.Uuid != null && uuids.Contains(d.Uuid))
                .Select(d => new { d.Uuid, d.NombreOriginal }));
        var porUuid = docs.GroupBy(d => d.Uuid!).ToDictionary(g => g.Key, g => g.First().NombreOriginal);
        dto.Operaciones = recientes.Select(o => new OperacionConProveedorDto
        {
            Fecha = o.Fecha.ToString("yyyy-MM-dd"), Poliza = $"{o.P.Poliza.Tipo} {o.P.Poliza.Numero}", Concepto = o.P.Poliza.Concepto,
            Tipo = o.Tipo, Forma = o.Forma, Importe = Math.Round(o.Importe, 2), Total = o.P.Poliza.Total, Uuid = o.P.Poliza.Uuid,
            Archivo = o.P.Poliza.Uuid is { } u && porUuid.TryGetValue(u.ToUpperInvariant(), out var a) ? a : null,
        }).ToList();

        dto.Avisos.AddRange(libro.Avisos);
        if (c.Saldo < 0)
        {
            dto.Avisos.Add("El saldo es a tu favor: se le pagó más de lo facturado (anticipo, pago duplicado o factura que falta).");
        }

        if (dto.Antiguedad.Sum(t => t.Importe) is var pendiente && c.Saldo > 0 && Math.Abs(pendiente - c.Saldo) >= 1)
        {
            dto.Avisos.Add("La antigüedad solo cuenta las compras registradas en la plataforma; el saldo trae además lo de la apertura u otros ajustes.");
        }

        return dto;
    }

    // ------------------------------------------------------------------------------------------- clientes

    public async Task<ClientesDto> GetClientesAsync(Guid organizacionId, int anio, int mes)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        Validar(anio, mes);
        var (libro, calculos) = await CalcularClientesAsync(organizacionId, anio, mes);
        var total = calculos.Values.Sum(c => c.VentasDelAnio);
        var dto = new ClientesDto
        {
            Anio = anio, Mes = mes, HayContabilidad = libro.Meses > 0, VentasDelAnio = Math.Round(total, 2),
            SaldoTotal = Math.Round(calculos.Values.Sum(c => c.Saldo), 2), Lista69B = Lista(),
            Clientes = calculos.Values.Select(c => ResumenDeCliente(new ClienteResumenDto(), c, total, anio, mes))
                .OrderByDescending(c => c.VentasDelAnio).ThenByDescending(c => c.Saldo).ToList(),
        };
        dto.Vencido = Math.Round(dto.Clientes.Sum(c => c.Vencido), 2);
        dto.Avisos.AddRange(libro.Avisos);
        dto.Dependencia = Dependencia(dto.Clientes.Where(c => !c.PublicoEnGeneral).Select(c => (c.Rfc, c.Nombre, c.VentasDelAnio)), (rfc, clase) =>
            dto.Clientes.Where(c => c.Rfc == rfc).ToList().ForEach(c => c.Clase = clase));
        if (dto.Dependencia is { } dep)
        {
            dep.PublicoEnGeneral = total == 0 ? 0 : Math.Round(dto.Clientes.Where(c => c.PublicoEnGeneral).Sum(c => c.VentasDelAnio) / total * 100, 1);
            if (dep.Principal > AnalisisDeConcentracion.PrincipalQueAlerta)
            {
                dto.Avisos.Add($"El {dep.Principal:N1} % de tus ventas facturadas a clientes con RFC es a {dep.PrincipalNombre}: si se va o se atrasa en pagar, tu flujo lo resiente de inmediato. Vale la pena ir sumando clientes y vigilar sus días de pago.");
            }
        }
        if (dto.Vencido > 0)
        {
            dto.Avisos.Add($"Hay ${dto.Vencido:N2} con más de 90 días sin cobrar: revisa la cobranza y, si ya es incobrable, cómo deducirlo (art. 27-XV LISR) y reconocerlo (NIF C-3).");
        }

        dto.Gobierno = await GobiernoAsync(organizacionId, dto);
        if (dto.Gobierno is { } gob)
        {
            if (gob.Porcentaje > AnalisisDeGobierno.PorcentajeQueAlerta)
            {
                dto.Avisos.Add($"El {gob.Porcentaje:N1} % de tus ventas del año es a gobierno. Si se atrasa, tu caja lo resiente: ten una línea de crédito o factoraje lista y no dependas de un solo pagador."
                    + (DateOnly.FromDateTime(Clock.Now) < AnalisisDeGobierno.Elecciones2027 ? " Con las elecciones del 6 de junio de 2027 y el cambio de autoridades, los pagos suelen frenarse: cobra lo pendiente antes." : ""));
            }

            if (gob.DiasPromedio is { } dg && dg > gob.PlazoDeLey * 2)
            {
                dto.Avisos.Add($"Gobierno te paga en unos {dg} días; la ley marca {gob.PlazoDeLey} ({gob.FundamentoDelPlazo}). Por el atraso puedes pedir los gastos financieros (en adquisiciones, solo si los solicitas: LAASSP art. 73); conviene revisarlo con tu abogado.");
            }
        }

        dto.VentasReales = await VentasRealesAsync(organizacionId, anio, mes);
        if (dto.VentasReales is { Estado: AnalisisDeVentasReales.Cayendo or AnalisisDeVentasReales.Estancado } vr)
        {
            dto.Avisos.Add(vr.Estado == AnalisisDeVentasReales.Cayendo
                ? $"Quitando la inflación, tus ventas de los últimos doce meses bajaron {-vr.CrecimientoReal:N1} % contra los doce anteriores (en pesos subieron {vr.CrecimientoNominal:N1} %). Revisa precios, clientes perdidos y competencia."
                : $"Quitando la inflación, tus ventas están prácticamente iguales que hace un año ({vr.CrecimientoReal:N1} % real). Si llevas así varios meses, puede ser el techo del negocio: vale la pena pensar en qué sigue.");
        }

        return dto;
    }

    public async Task<ClientesDto> MarcarGobiernoAsync(Guid organizacionId, int anio, int mes, MarcarGobiernoDto entrada)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Subir);
        var rfc = (entrada.Rfc ?? "").Trim().ToUpperInvariant();
        if (rfc.Length is < 12 or > 13)
        {
            throw new UserFriendlyException("Ese RFC no es válido.");
        }

        var nivel = (entrada.Nivel ?? "").Trim().ToLowerInvariant();
        if (nivel.Length > 0 && nivel is not (AnalisisDeGobierno.Federal or AnalisisDeGobierno.Estatal or AnalisisDeGobierno.Municipal
                or AnalisisDeGobierno.Paraestatal or AnalisisDeGobierno.Publico or "no"))
        {
            throw new UserFriendlyException("El nivel es federal, estatal, municipal, paraestatal, público o no.");
        }

        var repo = LazyServiceProvider.LazyGetRequiredService<IRepository<ClasificacionDeClientes, Guid>>();
        var fila = await repo.FirstOrDefaultAsync(x => x.OrganizacionId == organizacionId);
        var marcas = GobiernoDeclarado(fila?.Datos);
        if (nivel.Length == 0)
        {
            marcas.Remove(rfc);
        }
        else
        {
            marcas[rfc] = nivel;
        }

        var datos = System.Text.Json.JsonSerializer.Serialize(new { gobierno = marcas });
        if (fila is null)
        {
            fila = new ClasificacionDeClientes(GuidGenerator.Create(), organizacionId);
            fila.Cambiar(datos);
            await repo.InsertAsync(fila, autoSave: true);
        }
        else
        {
            fila.Cambiar(datos);
            await repo.UpdateAsync(fila, autoSave: true);
        }

        return await GetClientesAsync(organizacionId, anio, mes);
    }

    private static Dictionary<string, string> GobiernoDeclarado(string? datos)
    {
        try
        {
            using var d = System.Text.Json.JsonDocument.Parse(string.IsNullOrWhiteSpace(datos) ? "{}" : datos);
            return d.RootElement.TryGetProperty("gobierno", out var g) && g.ValueKind == System.Text.Json.JsonValueKind.Object
                ? g.EnumerateObject().Where(p => p.Value.ValueKind == System.Text.Json.JsonValueKind.String)
                    .ToDictionary(p => p.Name, p => p.Value.GetString()!, StringComparer.OrdinalIgnoreCase)
                : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
        catch (System.Text.Json.JsonException)
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    /// <summary>Ventas a gobierno del año: por el nombre del cliente o lo que se declaró; plazo de obra si el negocio construye (SCIAN 23).</summary>
    private async Task<VentasAGobiernoDto?> GobiernoAsync(Guid organizacionId, ClientesDto clientes)
    {
        var repo = LazyServiceProvider.LazyGetRequiredService<IRepository<ClasificacionDeClientes, Guid>>();
        var marcas = GobiernoDeclarado((await repo.FirstOrDefaultAsync(x => x.OrganizacionId == organizacionId))?.Datos);
        var perfil = await _perfiles.GetAsync(organizacionId);
        var actividades = ClasificadorScian.Actividades(perfil.Campos.FirstOrDefault(c => c.Clave == CamposDelPerfil.ActividadesEconomicas)?.Valor);
        var obra = ClasificadorScian.Sugerir(actividades).FirstOrDefault()?.Codigo.StartsWith("23", StringComparison.Ordinal) == true;
        var r = AnalisisDeGobierno.Calcular(clientes.Clientes.Where(c => !c.PublicoEnGeneral).Select(c => new AnalisisDeGobierno.Cliente(
            c.Rfc, c.Nombre, c.VentasDelAnio, c.Saldo, c.Vencido, c.DiasPromedioDeCobro, marcas.GetValueOrDefault(c.Rfc))), clientes.VentasDelAnio, obra);
        if (r is null)
        {
            return null;
        }

        foreach (var g in r.Clientes)
        {
            clientes.Clientes.Where(c => c.Rfc == g.Rfc).ToList().ForEach(c => c.Gobierno = g.Nivel);
        }

        return new VentasAGobiernoDto
        {
            Ventas = r.Ventas, Porcentaje = r.Porcentaje, PorNivel = r.PorNivel, Saldo = r.Saldo, Vencido = r.Vencido, DiasPromedio = r.DiasPromedio,
            PlazoDeLey = r.PlazoDeLey,
            FundamentoDelPlazo = obra ? "obra pública: 20 días naturales desde que se autoriza la estimación, LOPSRM art. 54"
                                      : "adquisiciones: 17 días hábiles desde que se verifica la factura, LAASSP art. 73",
            Clientes = r.Clientes.Select(g => new ClienteDeGobiernoDto
            {
                Rfc = g.Rfc, Nombre = g.Nombre, Nivel = g.Nivel, Declarado = g.Declarado, Ventas = g.Ventas, Porcentaje = g.Porcentaje,
                Saldo = g.Saldo, Vencido = g.Vencido, DiasDeCobro = g.DiasDeCobro, DiasDeMas = g.DiasDeMas,
            }).ToList(),
        };
    }

    /// <summary>Ventas facturadas (ingresos menos notas de crédito, vigentes, sin IVA) de 24 meses, sin inflación con el INPC.</summary>
    private async Task<VentasRealesDto> VentasRealesAsync(Guid organizacionId, int anio, int mes)
    {
        var indice = LazyServiceProvider.LazyGetRequiredService<Economia.IIndiceDePrecios>();
        if (!indice.EstaConfigurado)
        {
            return new VentasRealesDto { Estado = "sin_indice", Nota = "Falta conectar el INPC de Banxico para quitarle la inflación a tus ventas." };
        }

        var rfc = await RfcDelClienteAsync(organizacionId);
        if (rfc.Length == 0)
        {
            return new VentasRealesDto { Estado = "sin_datos", Nota = "Falta el RFC en el perfil fiscal." };
        }

        var hasta = new DateOnly(anio, mes, DateTime.DaysInMonth(anio, mes));
        var desde = new DateOnly(anio, mes, 1).AddMonths(-23);
        await _lector.LeerPendientesAsync(organizacionId, 2000);
        var docs = await _documentos.GetQueryableAsync();
        var q = from x in (await _renglones.GetQueryableAsync()).Where(x => x.OrganizacionId == organizacionId && x.EmisorRfc == rfc)
                join d in docs on x.DocumentoId equals d.Id
                where x.Fecha >= desde && x.Fecha <= hasta && (x.TipoDeComprobante == "I" || x.TipoDeComprobante == "E")
                      && (d.EstatusSat == null || d.EstatusSat != "Cancelado")
                select new { x.Fecha, x.TipoDeComprobante, x.Importe, x.Descuento, x.TipoDeCambio };
        var filas = await _ejecutor.ToListAsync(q.Take(200_000));
        var ventas = filas.GroupBy(f => f.Fecha.Year * 100 + f.Fecha.Month).ToDictionary(g => g.Key,
            g => g.Sum(f => (f.TipoDeComprobante == "E" ? -1 : 1) * (f.Importe - f.Descuento) * (f.TipoDeCambio > 0 ? f.TipoDeCambio : 1)));

        IReadOnlyDictionary<int, decimal> inpc;
        try
        {
            inpc = await indice.InpcAsync(anio - 3);
        }
        catch (Economia.IndiceNoDisponibleException ex)
        {
            Logger.LogWarning("INPC no disponible: {Mensaje}", ex.Message);
            return new VentasRealesDto { Estado = "sin_indice", Nota = "Banxico no respondió; intenta más tarde." };
        }

        var r = AnalisisDeVentasReales.Calcular(ventas, inpc, anio * 100 + mes);
        if (r is null)
        {
            return new VentasRealesDto { Estado = "sin_datos", Nota = $"Hacen falta al menos {AnalisisDeVentasReales.MesesMinimos} meses con facturas de venta en cada uno de los dos últimos años." };
        }

        return new VentasRealesDto
        {
            Estado = r.Estado, UltimosDoceNominal = r.UltimosDoceNominal, AnterioresDoceNominal = r.AnterioresDoceNominal,
            CrecimientoNominal = r.CrecimientoNominal, UltimosDoceReal = r.UltimosDoceReal, AnterioresDoceReal = r.AnterioresDoceReal,
            CrecimientoReal = r.CrecimientoReal, Inflacion = r.Inflacion, MesDelIndice = $"{r.MesDelIndice / 100}-{r.MesDelIndice % 100:00}",
            Meses = r.Meses.Select(m => new VentaRealDelMesDto { Periodo = $"{m.Clave / 100}-{m.Clave % 100:00}", Nominal = m.Nominal, Real = m.Real }).ToList(),
        };
    }

    public async Task<FichaDeClienteDto> GetClienteAsync(Guid organizacionId, int anio, int mes, string rfc)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        Validar(anio, mes);
        rfc = (rfc ?? "").Trim().ToUpperInvariant();
        var (libro, calculos) = await CalcularClientesAsync(organizacionId, anio, mes);
        if (!calculos.TryGetValue(rfc, out var c))
        {
            throw new EntityNotFoundException(typeof(FichaDeClienteDto), rfc);
        }

        var total = calculos.Values.Sum(x => x.VentasDelAnio);
        var dto = ResumenDeCliente(new FichaDeClienteDto { Anio = anio, Mes = mes }, c, total, anio, mes);
        var orden = calculos.Values.OrderByDescending(x => x.VentasDelAnio).Select(x => x.Rfc).ToList();
        dto.Lugar = orden.IndexOf(rfc) + 1;
        dto.DeCuantos = orden.Count;
        dto.VentasACredito = Math.Round(c.ACreditoDelAnio, 2);
        dto.VentasDeContado = Math.Round(c.DeContadoDelAnio, 2);
        dto.CobradoEnElAnio = Math.Round(c.CobradoEnElAnio, 2);
        dto.Lista69B = Lista();
        if (dto.Situacion69B is { } s)
        {
            dto.Explicacion69B = ListaSat69B.Significado(s).Explicacion;
        }

        dto.Antiguedad = AnalisisDeClientes.Antiguedad(c, anio, mes).Select(t => new TramoDeAntiguedadDto { Tramo = t.Tramo, Importe = t.Importe }).ToList();
        dto.PorMes = c.PorMes.Select(kv => new ComprasDelMesDto
        {
            Periodo = $"{kv.Key / 100}-{kv.Key % 100:00}", Compras = Math.Round(kv.Value.Ventas, 2), Pagos = Math.Round(kv.Value.Cobros, 2),
        }).ToList();
        var recientes = c.Operaciones.OrderByDescending(o => o.Fecha).ThenByDescending(o => o.P.Poliza.Numero).ToList();
        dto.OperacionesRecortadas = recientes.Count > MaxOperaciones;
        dto.Operaciones = await OperacionesAsync(organizacionId, recientes.Take(MaxOperaciones).ToList());
        dto.Avisos.AddRange(libro.Avisos);
        if (c.Saldo < 0)
        {
            dto.Avisos.Add("El saldo es a su favor: te pagó más de lo facturado (anticipo, pago duplicado o factura que falta).");
        }

        if (dto.Vencido > 0)
        {
            dto.Avisos.Add("Tiene saldo con más de 90 días: llámale, documenta la gestión de cobro (correos, estados de cuenta) y, si no se recupera, revisa la deducción por incobrable (art. 27-XV LISR).");
        }

        return dto;
    }

    private async Task<(HojaContable.Libro Libro, Dictionary<string, AnalisisDeClientes.Calculo> Calculos)> CalcularClientesAsync(Guid organizacionId, int anio, int mes)
    {
        var libro = await _hoja.LibroAsync(organizacionId, anio, mes);
        var polizas = libro.Movimientos.GroupBy(m => m.Poliza).Select(g => new AnalisisDeProveedores.PolizaDelLibro(g.First().Clave, g.Key));
        return (libro, AnalisisDeClientes.Calcular(polizas, anio, mes, HojaContable.NombreDelTercero));
    }

    private T ResumenDeCliente<T>(T dto, AnalisisDeClientes.Calculo c, decimal total, int anio, int mes) where T : ClienteResumenDto
    {
        dto.Rfc = c.Rfc;
        dto.PublicoEnGeneral = c.Rfc is "XAXX010101000" or "XEXX010101000";
        dto.Nombre = dto.PublicoEnGeneral ? (c.Rfc == "XEXX010101000" ? "Público en general (extranjero)" : "Público en general (ventas de mostrador)")
            : c.Nombre.Length > 0 ? c.Nombre : c.Rfc;
        dto.VentasDelAnio = c.VentasDelAnio;
        dto.Saldo = c.Saldo;
        dto.Concentracion = total == 0 ? 0 : Math.Round(c.VentasDelAnio / total * 100, 1);
        dto.DiasPromedioDeCobro = c.DiasPromedioDeCobro;
        dto.PorcentajeACredito = c.PorcentajeACredito;
        dto.Vencido = AnalisisDeClientes.Antiguedad(c, anio, mes).Last().Importe;
        if (!dto.PublicoEnGeneral && _lista.Buscar(c.Rfc) is { } r)
        {
            dto.Situacion69B = r.Situacion;
            dto.Nivel69B = ListaSat69B.Significado(r.Situacion).Nivel;
        }

        return dto;
    }

    /// <summary>Las operaciones con su archivo de origen (por UUID).</summary>
    private async Task<List<OperacionConProveedorDto>> OperacionesAsync(Guid organizacionId, List<AnalisisDeProveedores.OperacionCalculada> operaciones)
    {
        var uuids = operaciones.Select(o => o.P.Poliza.Uuid?.ToUpperInvariant()).Where(u => !string.IsNullOrEmpty(u)).Distinct().ToList();
        var docs = uuids.Count == 0
            ? []
            : await _ejecutor.ToListAsync((await _documentos.GetQueryableAsync())
                .Where(d => d.OrganizacionId == organizacionId && d.Uuid != null && uuids.Contains(d.Uuid))
                .Select(d => new { d.Uuid, d.NombreOriginal }));
        var porUuid = docs.GroupBy(d => d.Uuid!).ToDictionary(g => g.Key, g => g.First().NombreOriginal);
        return operaciones.Select(o => new OperacionConProveedorDto
        {
            Fecha = o.Fecha.ToString("yyyy-MM-dd"), Poliza = $"{o.P.Poliza.Tipo} {o.P.Poliza.Numero}", Concepto = o.P.Poliza.Concepto,
            Tipo = o.Tipo, Forma = o.Forma, Importe = Math.Round(o.Importe, 2), Total = o.P.Poliza.Total, Uuid = o.P.Poliza.Uuid,
            Archivo = o.P.Poliza.Uuid is { } u && porUuid.TryGetValue(u.ToUpperInvariant(), out var a) ? a : null,
        }).ToList();
    }

    // ------------------------------------------------------------------------------------------- bancos

    public async Task<BancosDelNegocioDto> GetBancosAsync(Guid organizacionId, int anio, int mes)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        Validar(anio, mes);
        var libro = await _hoja.LibroAsync(organizacionId, anio, mes);
        var polizas = libro.Movimientos.GroupBy(m => m.Poliza).Select(g => new AnalisisDeProveedores.PolizaDelLibro(g.First().Clave, g.Key)).ToList();
        var inicial = libro.Apertura.Where(a => AnalisisDeBancos.EsDinero(a.Cuenta)).Sum(a => a.Deudor - a.Acreedor);
        var b = AnalisisDeBancos.Calcular(polizas, inicial, anio, mes,
            c => HojaContable.DelCatalogo(c)?.Nombre ?? HojaContable.DelCatalogo(HojaContable.Rubro(c))?.Nombre ?? "");
        var saldos = HojaContable.Saldos(libro, null, conApertura: true);
        decimal Saldo(string prefijo) => Math.Round(saldos.Where(s => s.Key.StartsWith(prefijo, StringComparison.Ordinal)).Sum(s => s.Value.Debe - s.Value.Haber), 2);

        var dto = new BancosDelNegocioDto
        {
            Anio = anio, Mes = mes, HayContabilidad = libro.Meses > 0, Saldo = b.Saldo, SaldoCaja = Saldo("101"), SaldoBancos = Saldo("102"),
            GastoDiario = b.GastoDiario, DiasDeEfectivo = b.GastoDiario > 0 ? (int)Math.Floor(b.Saldo / b.GastoDiario) : null,
            Comisiones = b.Comisiones, Intereses = b.Intereses,
            PorMes = b.PorMes.Select(f => new FlujoDelMesDto { Periodo = $"{f.Clave / 100}-{f.Clave % 100:00}", Entradas = f.Entradas, Salidas = f.Salidas, Saldo = f.Saldo }).ToList(),
        };
        List<ConceptoDeFlujoDto> Conceptos(Dictionary<string, decimal> d)
        {
            var total = d.Values.Sum();
            return d.OrderByDescending(kv => kv.Value).Select(kv => new ConceptoDeFlujoDto
            {
                Concepto = kv.Key, Importe = Math.Round(kv.Value, 2), Porcentaje = total == 0 ? 0 : Math.Round(kv.Value / total * 100, 1),
            }).ToList();
        }

        dto.Salidas = Conceptos(b.Salidas);
        dto.Entradas = Conceptos(b.Entradas);

        // Lo que viene: lo que se debe a proveedores y lo que deben los clientes (con su antigüedad)
        var proveedores = AnalisisDeProveedores.Calcular(polizas, anio, mes, HojaContable.NombreDelTercero).Values.ToList();
        var clientes = AnalisisDeClientes.Calcular(polizas, anio, mes, HojaContable.NombreDelTercero).Values.ToList();
        dto.PorPagar = Math.Round(proveedores.Where(p => p.Saldo > 0).Sum(p => p.Saldo), 2);
        dto.PorPagarVencido = Math.Round(proveedores.Sum(p => AnalisisDeProveedores.Antiguedad(p, anio, mes).Skip(2).Sum(t => t.Importe)), 2);
        dto.PorCobrar = Math.Round(clientes.Where(c => c.Saldo > 0).Sum(c => c.Saldo), 2);
        dto.PorCobrarVencido = Math.Round(clientes.Sum(c => AnalisisDeClientes.Antiguedad(c, anio, mes).Skip(2).Sum(t => t.Importe)), 2);

        // Las próximas 13 semanas al ritmo de los últimos tres meses, y el escenario de que el cliente principal compre la mitad
        var ventas = clientes.Sum(c => c.VentasDelAnio);
        var principal = clientes.Where(c => c.Rfc is not ("XAXX010101000" or "XEXX010101000")).MaxBy(c => c.VentasDelAnio);
        var parte = ventas > 0 && principal is not null ? principal.VentasDelAnio / ventas : 0;
        var proy = AnalisisDeProyeccion.Calcular(b.Saldo, b.PorMes.Select(f => new AnalisisDeProyeccion.Mes(f.Clave / 100, f.Clave % 100, f.Entradas, f.Salidas)),
            parte, new DateOnly(anio, mes, 1).AddMonths(1));
        if (proy is not null)
        {
            dto.Proyeccion = new ProyeccionDeEfectivoDto
            {
                EntradaSemanal = proy.EntradaSemanal, SalidaSemanal = proy.SalidaSemanal, EntradaSemanalPresion = proy.EntradaSemanalPresion,
                PrincipalPorcentaje = Math.Round(parte * 100, 1), PrincipalNombre = principal?.Nombre ?? "",
                Semanas = proy.Semanas.Select(s => new SemanaProyectadaDto { Inicio = s.Inicio.ToString("yyyy-MM-dd"), Normal = s.Normal, Presion = s.Presion }).ToList(),
                EnRojoNormal = proy.EnRojoNormal?.ToString("yyyy-MM-dd"), EnRojoPresion = proy.EnRojoPresion?.ToString("yyyy-MM-dd"),
            };
            if (proy.EnRojoNormal is { } rojo)
            {
                dto.Avisos.Add($"Si sigues al ritmo de los últimos tres meses, en la semana del {rojo:dd/MM/yyyy} el dinero de caja y bancos ya no alcanza: es momento de acelerar cobros, mover pagos o buscar una línea de crédito antes de que urja.");
            }
            else if (proy.EnRojoPresion is { } rojoPresion && parte > 0)
            {
                dto.Avisos.Add($"Al ritmo actual alcanza las 13 semanas, pero si {principal!.Nombre} te comprara la mitad, en la semana del {rojoPresion:dd/MM/yyyy} el dinero ya no alcanzaría.");
            }
        }

        // Capacidad de pago: la utilidad de operación del año promediada al mes
        var resultados = await GetResultadosAsync(organizacionId, anio, mes);
        if (resultados.MesesConPolizas > 0)
        {
            var mensual = Math.Round(resultados.UtilidadDeOperacion / resultados.MesesConPolizas, 2);
            dto.Capacidad = new CapacidadDeCreditoDto
            {
                UtilidadDeOperacionMensual = mensual, Meses = resultados.MesesConPolizas,
                PagoMaximo = mensual > 0 ? Math.Round(mensual / 1.25m, 2) : 0,
            };
        }

        // Los estados de cuenta: la última conciliación hasta el mes
        var clave = anio * 100 + mes;
        var conciliacion = (await _conciliaciones.GetListAsync(x => x.OrganizacionId == organizacionId && x.Anio * 100 + x.Mes <= clave))
            .OrderByDescending(x => x.Anio * 100 + x.Mes).FirstOrDefault();
        if (conciliacion is not null && System.Text.Json.JsonSerializer.Deserialize<MotorFiscal.ResultadoDeConciliacion>(conciliacion.Resultado) is { } r)
        {
            dto.MesConciliado = $"{conciliacion.Anio}-{conciliacion.Mes:00}";
            dto.ConciliadaUtc = conciliacion.ConciliadaUtc;
            static string Ultimos(string cuenta) => cuenta.Length <= 4 ? cuenta : "••" + cuenta[^4..];
            var movimientos = r.Movimientos.Count > 0 ? r.Movimientos : r.Cuentas.SelectMany(c => c.Movimientos).ToList();
            foreach (var c in r.Cuentas)
            {
                var deLaCuenta = movimientos.Where(m => (m.Cuenta ?? c.Cuenta) == c.Cuenta).ToList();
                var sinFactura = deLaCuenta.Where(m => m.Conciliacion?.Estado == "sin_factura").ToList();
                dto.Cuentas.Add(new CuentaBancariaDto
                {
                    Banco = c.Banco, Cuenta = Ultimos(c.Cuenta), Tipo = c.Tipo,
                    Periodo = c.PeriodoInicial is null ? c.PeriodoFinal : $"{c.PeriodoInicial} al {c.PeriodoFinal}",
                    SaldoFinal = c.Movimientos.LastOrDefault(m => m.Saldo != null)?.Saldo, Cuadra = c.Cuadra,
                    Movimientos = deLaCuenta.Count, Conciliados = deLaCuenta.Count(m => m.Conciliacion?.Estado is "conciliado" or "combinacion" or "traspaso"),
                    SinFactura = sinFactura.Count, ImporteSinFactura = Math.Round(sinFactura.Sum(m => m.Importe), 2),
                    SaldoPromedio = c.Movimientos.Where(m => m.Saldo != null).Select(m => m.Saldo!.Value).DefaultIfEmpty().Average() is var prom
                                    && c.Movimientos.Any(m => m.Saldo != null) ? Math.Round(prom, 2) : null,
                    Depositos = deLaCuenta.Count(m => m.Naturaleza.Trim().Equals("abono", StringComparison.OrdinalIgnoreCase)),
                    Cargos = deLaCuenta.Count(m => m.Naturaleza.Trim().Equals("cargo", StringComparison.OrdinalIgnoreCase)),
                    DepositosEnEfectivo = deLaCuenta.Count(m => m.Naturaleza.Trim().Equals("abono", StringComparison.OrdinalIgnoreCase)
                                                                && m.Concepto.Contains("EFECTIVO", StringComparison.OrdinalIgnoreCase)),
                });
            }

            dto.SinFactura = movimientos.Where(m => m.Conciliacion?.Estado == "sin_factura").OrderByDescending(m => m.Importe).Take(50)
                .Select(m => new MovimientoSinFacturaDto
                {
                    Fecha = m.Fecha, Banco = m.Banco ?? "", Concepto = m.Concepto, Contraparte = m.Contraparte, Importe = m.Importe,
                    Entrada = m.Naturaleza.Trim().Equals("abono", StringComparison.OrdinalIgnoreCase),
                }).ToList();
            if (dto.MesConciliado != $"{anio}-{mes:00}")
            {
                dto.Avisos.Add($"La última conciliación con estados de cuenta es de {dto.MesConciliado}: concilia {mes:00}/{anio} para ver los saldos del banco de este mes.");
            }
            else if (dto.Cuentas.Count > 0 && dto.Cuentas.All(c => c.SaldoFinal != null)
                     && Math.Abs(dto.Cuentas.Sum(c => c.SaldoFinal!.Value) - dto.SaldoBancos) >= 1)
            {
                dto.Avisos.Add($"El saldo de los estados de cuenta ({dto.Cuentas.Sum(c => c.SaldoFinal!.Value):N2}) no coincide con el de la contabilidad ({dto.SaldoBancos:N2}): hay partidas en tránsito o algo sin registrar.");
            }
        }
        else
        {
            dto.Avisos.Add("Todavía no hay estados de cuenta conciliados: sube los estados de cuenta del banco para ver el saldo de cada cuenta y lo que no tiene factura.");
        }

        dto.Avisos.AddRange(libro.Avisos);
        dto.MonedaExtranjera = await MonedaExtranjeraAsync(organizacionId, anio, mes);
        dto.Seguros = await SegurosAsync(organizacionId, anio, mes);
        foreach (var m in dto.MonedaExtranjera?.Monedas.Where(m => m.Sensibilidad < 0 && m.ComprasPesos > 0) ?? [])
        {
            dto.Avisos.Add($"Compras {m.ComprasOriginal:N2} {m.Moneda} al año y vendes {m.VentasOriginal:N2} {m.Moneda}: si el {m.Moneda} sube 10 %, tu costo sube unos ${-m.Sensibilidad:N0} sin que suba tu ingreso. Revisa si puedes pasarlo al precio, pactar el tipo de cambio con tu proveedor o cubrirte.");
        }

        if (dto.DiasDeEfectivo is < 30 and >= 0 && dto.PorPagar > dto.Saldo)
        {
            dto.Avisos.Add($"El dinero alcanza para unos {dto.DiasDeEfectivo} días de salidas y se debe más a proveedores de lo que hay en caja y bancos: prioriza pagos y acelera la cobranza.");
        }

        return dto;
    }

    // ------------------------------------------------------------------------------------------- riesgos

    public async Task<MapaDeRiesgosDto> GetRiesgosAsync(Guid organizacionId, int anio, int mes)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        Validar(anio, mes);
        var b = await GetBancosAsync(organizacionId, anio, mes);
        var p = await GetProveedoresAsync(organizacionId, anio, mes);
        var c = await GetClientesAsync(organizacionId, anio, mes);
        static MapaDeRiesgos.Dependencia? Dep(DependenciaDto? d) => d is null ? null : new(d.Hhi, d.Principal, d.PrincipalNombre);
        static DateOnly? Fecha(string? s) => DateOnly.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, out var f) ? f : null;
        var peor = b.MonedaExtranjera?.Monedas.OrderBy(m => m.Sensibilidad).FirstOrDefault();
        var pm = await LazyServiceProvider.LazyGetRequiredService<Permisos.IPermisosAppService>().GetAsync(organizacionId);
        var riesgos = MapaDeRiesgos.Armar(new MapaDeRiesgos.Entrada
        {
            HayContabilidad = b.HayContabilidad, Saldo = b.Saldo, DiasDeEfectivo = b.DiasDeEfectivo, HayProyeccion = b.Proyeccion is not null,
            EnRojoNormal = Fecha(b.Proyeccion?.EnRojoNormal), EnRojoPresion = Fecha(b.Proyeccion?.EnRojoPresion),
            UtilidadDeOperacionMensual = b.Capacidad?.UtilidadDeOperacionMensual,
            Clientes = Dep(c.Dependencia), Proveedores = Dep(p.Dependencia), VentasDelAnio = c.VentasDelAnio,
            SensibilidadCambiaria = Math.Min(0, peor?.Sensibilidad ?? 0), Moneda = peor?.Moneda ?? "",
            Proveedores69BGrave = p.Proveedores.Count(x => x.Nivel69B == "grave"), Proveedores69BAlerta = p.Proveedores.Count(x => x.Nivel69B == "alerta"),
            Clientes69BGrave = c.Clientes.Count(x => x.Nivel69B == "grave"), Clientes69BAlerta = c.Clientes.Count(x => x.Nivel69B == "alerta"),
            PorCobrar = b.PorCobrar, PorCobrarVencido = b.PorCobrarVencido, PorPagar = b.PorPagar, PorPagarVencido = b.PorPagarVencido,
            PosiblesDuplicados = p.PosiblesDuplicados.Count, Seguros = b.Seguros.Count,
            Recurrentes = p.Recurrentes.Count, RecurrentesAlAnio = p.Recurrentes.Sum(r => r.ImporteTipico) * 12,
            VentasReales = c.VentasReales?.Estado ?? "", CrecimientoReal = c.VentasReales?.CrecimientoReal ?? 0,
            CrecimientoNominal = c.VentasReales?.CrecimientoNominal ?? 0,
            GobiernoPorcentaje = c.Gobierno?.Porcentaje ?? 0, GobiernoDias = c.Gobierno?.DiasPromedio, GobiernoPlazo = c.Gobierno?.PlazoDeLey ?? 0,
            GobiernoVencido = c.Gobierno?.Vencido ?? 0,
            PermisosCubierto = pm.Cubierto && pm.Giro != null,
            PermisosVencidos = pm.Registros.Count(x => x.Estado == Permisos.CalendarioDePermisos.Vencido),
            PermisosPorVencer = pm.Registros.Count(x => x.Estado == Permisos.CalendarioDePermisos.PorVencer),
            PermisosSinRegistro = pm.SinRegistro.Count(x => x.StartsWith("M-", StringComparison.Ordinal) && x != "M-ALC"),
            AlcoholSinLicencia = pm.CompraAlcohol && !pm.TieneLicenciaDeAlcohol,
            Hoy = DateOnly.FromDateTime(Clock.Now),
        });
        return new MapaDeRiesgosDto
        {
            Anio = anio, Mes = mes,
            Riesgos = riesgos.Select(r => new RiesgoDto { Clave = r.Clave, Nombre = r.Nombre, Nivel = r.Nivel, Senal = r.Senal, QueHacer = r.QueHacer, Pestana = r.Pestana }).ToList(),
        };
    }

    // ------------------------------------------------------------------------------------------- inventarios

    public async Task<InventariosDto> GetInventariosAsync(Guid organizacionId, int anio, int mes)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        Validar(anio, mes);
        var libro = await _hoja.LibroAsync(organizacionId, anio, mes);
        var polizas = libro.Movimientos.GroupBy(m => m.Poliza).Select(g => new AnalisisDeProveedores.PolizaDelLibro(g.First().Clave, g.Key)).ToList();
        var apertura = libro.Apertura.GroupBy(a => a.Cuenta).ToDictionary(g => g.Key, g => g.Sum(a => a.Deudor - a.Acreedor), StringComparer.Ordinal);
        int? primera = libro.ClaveApertura ?? (libro.Movimientos.Count > 0 ? libro.Movimientos.Min(m => m.Clave) : null);
        var inv = AnalisisDeInventarios.Calcular(polizas, apertura, primera, anio, mes);

        var dto = new InventariosDto
        {
            Anio = anio, Mes = mes, HayContabilidad = libro.Meses > 0, HayInventario = inv.HayMovimientos || inv.Saldo != 0,
            Saldo = inv.Saldo, Estimacion = inv.Estimacion, SaldoNeto = Math.Round(inv.Saldo - inv.Estimacion, 2),
            Cuentas = inv.PorCuenta.Where(kv => kv.Value != 0).OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => new SaldoDeCuentaDto { Clave = kv.Key, Nombre = HojaContable.DelCatalogo(kv.Key)?.Nombre ?? kv.Key, Saldo = kv.Value }).ToList(),
            PorMes = inv.PorMes.Select(m => new InventarioDelMesDto
            {
                Periodo = $"{m.Clave / 100}-{m.Clave % 100:00}", Entradas = m.Entradas, Salidas = m.Salidas, Saldo = m.Saldo,
                CostoDeVentas = m.CostoDeVentas, Ventas = m.Ventas,
            }).ToList(),
            CostoDeVentasDelAnio = inv.CostoDeVentasDelAnio, VentasDelAnio = inv.VentasDelAnio, MargenBruto = inv.MargenBruto,
            InventarioPromedio = inv.InventarioPromedio, Rotacion = inv.Rotacion, DiasDeInventario = inv.DiasDeInventario,
            DiasDeLentoMovimiento = AnalisisDeInventarios.DiasDeLentoMovimiento,
        };

        // El ciclo del dinero: días que la mercancía está en bodega + días que tardan en pagarte − días que tardas en pagar
        var clientes = AnalisisDeClientes.Calcular(polizas, anio, mes, HojaContable.NombreDelTercero).Values;
        var proveedores = AnalisisDeProveedores.Calcular(polizas, anio, mes, HojaContable.NombreDelTercero).Values;
        dto.DiasDeCobro = AnalisisDeInventarios.Ponderado(clientes.SelectMany(c => c.Cobrados));
        dto.DiasDePago = AnalisisDeInventarios.Ponderado(proveedores.SelectMany(p => p.Pagados));
        if (dto.DiasDeInventario is { } di)
        {
            dto.CicloDelDinero = di + (dto.DiasDeCobro ?? 0) - (dto.DiasDePago ?? 0);
        }

        // Los productos, de los conceptos de los CFDI de los doce meses
        await _lector.LeerPendientesAsync(organizacionId, 2000);
        var hasta = new DateOnly(anio, mes, DateTime.DaysInMonth(anio, mes));
        var rfcCliente = await RfcDelClienteAsync(organizacionId);
        var filas = await FilasAsync(r => r.OrganizacionId == organizacionId, hasta.AddYears(-1).AddDays(1), hasta);
        dto.HayRenglones = filas.Count > 0;
        var compras = filas.Where(f => f.ReceptorRfc == rfcCliente).Select(f => ALinea(f, false)).ToList();
        var ventas = filas.Where(f => f.EmisorRfc == rfcCliente).Select(f => ALinea(f, true)).ToList();
        var productos = AnalisisDeInventarios.Productos(compras, ventas, hasta);
        dto.LentoMovimiento = productos.Count(p => p.LentoMovimiento);
        dto.ValorLentoMovimiento = Math.Round(productos.Where(p => p.LentoMovimiento).Sum(p => p.ValorDeExistencia), 2);
        dto.ProductosRecortados = productos.Count > MaxProductos;
        dto.Productos = productos.Take(MaxProductos).Select(p => new ProductoDeInventarioDto
        {
            Clave = p.Clave, ClaveUnidad = p.ClaveUnidad, Unidad = p.Unidad, Descripcion = p.Descripcion, Comprado = p.Comprado,
            CostoPromedio = p.CostoPromedio, Vendido = p.Vendido, PrecioPromedio = p.PrecioPromedio, Margen = p.Margen, Existencia = p.Existencia,
            ValorDeExistencia = p.ValorDeExistencia, UltimaCompra = p.UltimaCompra.ToString("yyyy-MM-dd"), UltimaVenta = p.UltimaVenta?.ToString("yyyy-MM-dd"),
            DiasSinVender = p.DiasSinVender, LentoMovimiento = p.LentoMovimiento,
        }).ToList();

        dto.Avisos.AddRange(libro.Avisos);
        if (dto.HayContabilidad && !dto.HayInventario)
        {
            dto.Avisos.Add(dto.CostoDeVentasDelAnio > 0
                ? "No hay cuenta de inventarios (115): el costo de ventas se registra directo. Si compras mercancía para revenderla, conviene llevar el inventario para saber qué tienes y cuánto vale (NIF C-4)."
                : "No hay inventarios en la contabilidad: si el negocio es de servicios es normal; si vendes mercancía, falta registrarla.");
        }

        if (inv.Saldo < 0)
        {
            dto.Avisos.Add("El inventario quedó negativo: se registró más salida que entrada (falta una compra o el costo de ventas se calculó de más).");
        }

        if (dto.HayInventario && dto.VentasDelAnio > 0 && dto.CostoDeVentasDelAnio == 0)
        {
            dto.Avisos.Add("Hay inventario y ventas, pero no costo de ventas en el año: falta registrar el costo de lo vendido.");
        }

        if (dto.DiasDeInventario is > 120)
        {
            dto.Avisos.Add($"La mercancía tarda unos {dto.DiasDeInventario} días en venderse: es dinero parado. Revisa qué no se mueve y compra en lotes más chicos.");
        }

        if (dto.LentoMovimiento > 0)
        {
            dto.Avisos.Add($"{dto.LentoMovimiento} producto(s) llevan más de {AnalisisDeInventarios.DiasDeLentoMovimiento} días sin venderse y les quedan existencias (unos ${dto.ValorLentoMovimiento:N0} a costo): considera promoción o devolución al proveedor. Si ya no sirven, destruirlos para deducirlos pide aviso al SAT 30 días antes (art. 27-XX LISR y 107 de su Reglamento); si son alimentos o medicinas, primero se ofrecen en donación (art. 32-F CFF).");
        }

        if (dto.HayInventario && mes == 12)
        {
            dto.Avisos.Add("Cierre del año: hay que levantar inventario físico de existencias (en personas morales, art. 76-IV LISR) y comparar contra este saldo; la diferencia se ajusta antes de la declaración anual.");
        }

        return dto;
    }

    // ------------------------------------------------------------------------------------------- arrendamientos

    public async Task<ArrendamientosDto> GetArrendamientosAsync(Guid organizacionId, int anio, int mes)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        Validar(anio, mes);
        var libro = await _hoja.LibroAsync(organizacionId, anio, mes);
        var polizas = libro.Movimientos.GroupBy(m => m.Poliza).Select(g => new AnalisisDeProveedores.PolizaDelLibro(g.First().Clave, g.Key)).ToList();
        var declaracion = await DeclaracionAsync(organizacionId);
        var declarados = declaracion.Arrendadores.ToDictionary(a => a.Rfc, StringComparer.Ordinal);
        var calculos = AnalisisDeArrendamientos.Calcular(polizas, anio, mes, NombreDeCuenta, HojaContable.NombreDelTercero,
            declarados.Keys.ToHashSet(StringComparer.Ordinal), declaracion.Cuentas);
        var rfcPropio = await RfcDelClienteAsync(organizacionId);
        var dto = new ArrendamientosDto
        {
            Anio = anio, Mes = mes, HayContabilidad = libro.Meses > 0, EsPersonaMoral = rfcPropio.Length == 12, Lista69B = Lista(),
            Declaracion = declaracion,
        };
        var inicio = new DateOnly(anio, mes, 1).AddMonths(-11);
        foreach (var c in calculos.Values.OrderByDescending(c => c.RentaDelAnio))
        {
            var dicho = declarados.GetValueOrDefault(c.Rfc);
            if (dicho?.Nombre is { Length: > 0 } nombreDicho)
            {
                c.Nombre = nombreDicho;
            }
            else if (c.Rfc == AnalisisDeArrendamientos.SinRfc)
            {
                c.Nombre = $"Renta sin RFC en la póliza (cuenta {string.Join(", ", declaracion.Cuentas)})";
            }

            var vigente = AnalisisDeArrendamientos.Vigente(c);
            var (isr, iva) = AnalisisDeArrendamientos.Esperado(c, dto.EsPersonaMoral);
            var a = new ArrendadorDto
            {
                Rfc = c.Rfc, Nombre = c.Nombre.Length > 0 ? c.Nombre : c.Rfc, PersonaFisica = c.PersonaFisica, RentaDelAnio = c.RentaDelAnio,
                EnCosto = c.EnCosto, EnGasto = c.EnGasto,
                Declarado = dicho != null, Local = dicho?.Local, Relacion = dicho?.Relacion, ParteRelacionada = dicho?.Relacion is "socio" or "grupo",
                RentaVigente = vigente?.Renta ?? 0, UltimoMes = vigente is { } v ? $"{v.Clave / 100}-{v.Clave % 100:00}" : "",
                Aumento = AnalisisDeArrendamientos.Aumento(c, anio, mes), MesesSinRenta = AnalisisDeArrendamientos.MesesSinRenta(c, anio, mes),
                IvaDelAnio = c.IvaDelAnio, RetencionIsr = c.RetencionIsr, RetencionIva = c.RetencionIva, RetencionIsrEsperada = isr,
                RetencionIvaEsperada = iva, Resico = c.EsResico, Saldo = c.Saldo, Deposito = c.Deposito, PagadoEnElAnio = c.PagadoEnElAnio,
                PorMes = c.RentaPorMes.Where(kv => kv.Key >= inicio.Year * 100 + inicio.Month)
                    .Select(kv => new RentaDelMesDto { Periodo = $"{kv.Key / 100}-{kv.Key % 100:00}", Renta = Math.Round(kv.Value, 2) }).ToList(),
                Operaciones = await OperacionesAsync(organizacionId,
                    c.Operaciones.OrderByDescending(o => o.Fecha).ThenByDescending(o => o.P.Poliza.Numero).Take(24).ToList()),
            };
            if (_lista.Buscar(c.Rfc) is { } r)
            {
                a.Situacion69B = r.Situacion;
                a.Nivel69B = ListaSat69B.Significado(r.Situacion).Nivel;
            }

            if (a.MesesSinRenta.Count > 0)
            {
                a.Avisos.Add($"No hay renta registrada en {string.Join(", ", a.MesesSinRenta)}: pide la factura de esos meses (sin CFDI la renta no se deduce ni se acredita su IVA).");
            }

            if (isr > 0 && a.RetencionIsr < isr - 1)
            {
                a.Avisos.Add($"Se retuvieron ${a.RetencionIsr:N2} de ISR y tocaban unos ${isr:N2} (10 % de la renta, art. 116 LISR; 1.25 % si el arrendador está en RESICO, art. 113-J): lo no retenido lo debe el negocio como responsable solidario (art. 26-I CFF).");
            }

            if (iva > 0 && a.RetencionIva < iva - 1)
            {
                a.Avisos.Add($"Se retuvieron ${a.RetencionIva:N2} de IVA y tocaban unos ${iva:N2} (dos terceras partes del IVA, art. 1-A LIVA y 3-I-c de su Reglamento).");
            }

            if (a.Aumento is > 10)
            {
                a.Avisos.Add($"La renta subió {a.Aumento:N1} % en el año: revisa que coincida con lo pactado en el contrato (muchos la ajustan con el INPC).");
            }

            if (a.Saldo > a.RentaVigente * 2 && a.RentaVigente > 0)
            {
                a.Avisos.Add($"Se le deben ${a.Saldo:N2}, más de dos meses de renta: revisa si hay pagos sin registrar.");
            }

            if (a.Nivel69B == "grave")
            {
                a.Avisos.Add("El arrendador está en la lista 69-B del SAT: sus facturas podrían no tener efectos fiscales.");
            }

            if (a.Declarado && a.RentaDelAnio == 0)
            {
                a.Avisos.Add("Dijiste que es tu arrendador, pero no hay pólizas con su RFC en el año: registra la renta con su factura (o dime en qué cuenta la registras).");
            }

            dto.Arrendadores.Add(a);
        }

        // Los que dijo que son sus arrendadores y no tienen ninguna póliza
        foreach (var d in declaracion.Arrendadores.Where(d => !calculos.ContainsKey(d.Rfc)))
        {
            dto.Arrendadores.Add(new ArrendadorDto
            {
                Rfc = d.Rfc, Nombre = d.Nombre ?? d.Rfc, PersonaFisica = d.Rfc.Length == 13, Declarado = true, Local = d.Local, Relacion = d.Relacion,
                ParteRelacionada = d.Relacion is "socio" or "grupo",
                Avisos = ["Dijiste que es tu arrendador, pero no hay pólizas con su RFC: registra la renta con su factura (o dime en qué cuenta la registras)."],
            });
        }

        // Partes relacionadas y familia: para todos, tengan o no pólizas
        foreach (var a in dto.Arrendadores)
        {
            if (a.ParteRelacionada)
            {
                a.Avisos.Add("Es parte relacionada (participa en la administración, el control o el capital de tu negocio, o es del mismo grupo; art. 179 LISR): "
                             + "la renta debe ser la que pactarían partes independientes (valor de mercado) y hay que conservar la documentación que lo demuestre (art. 76-IX LISR)"
                             + (dto.EsPersonaMoral ? "; como persona moral, también la información de operaciones con partes relacionadas (art. 76-X y XII)." : "."));
            }
            else if (a.Relacion == "familiar")
            {
                a.Avisos.Add("Es familiar: si además participa en la administración, el control o el capital de tu negocio, es parte relacionada (art. 179 LISR) y la renta debe ser a valor de mercado. Aunque no lo sea, ten contrato por escrito, factura de cada mes y pagos por transferencia: una renta entre familia sin soporte es de lo primero que el SAT cuestiona.");
            }
        }

        dto.Locales = dto.Arrendadores.Where(a => !string.IsNullOrWhiteSpace(a.Local)).GroupBy(a => a.Local!.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => new RentaDelLocalDto { Local = g.First().Local!.Trim(), RentaMensual = Math.Round(g.Sum(a => a.RentaVigente), 2), Arrendadores = g.Count() })
            .OrderByDescending(l => l.RentaMensual).ToList();
        dto.RentaDelAnio = Math.Round(dto.Arrendadores.Sum(a => a.RentaDelAnio), 2);
        dto.RentaMensual = Math.Round(dto.Arrendadores.Where(a => string.CompareOrdinal(a.UltimoMes, $"{inicio:yyyy-MM}") >= 0).Sum(a => a.RentaVigente), 2);
        dto.Avisos.AddRange(libro.Avisos);
        if (dto.Arrendadores.Any(a => a.RentaDelAnio > 0))
        {
            dto.Avisos.Add("En la contabilidad (NIF D-5), la renta va directo a resultados solo si el contrato es de corto plazo sin opción de compra "
                           + "(la ONIF 6 lo ubica en 12 meses o menos) o el bien es de bajo valor (párrafos 20.3 y 20.4); si no, se reconoce un activo por derecho de uso "
                           + "y un pasivo por arrendamiento (41.1). Si el local se usa para producir o dar el servicio, su costo va al costo de producción "
                           + "(C-4, 44.3.3, y C-6, 46.2.1.7); el de oficinas y ventas, a gasto. Esto es contable: la deducción fiscal de la renta se revisa aparte.");
        }

        var motivo = declaracion.SinRenta switch
        {
            "propio" => "el local es tuyo",
            "casa" => "el negocio está en tu casa",
            "prestado" => "el local es prestado",
            _ => null,
        };
        if (motivo != null && dto.Arrendadores.Count == 0)
        {
            dto.Avisos.Add($"Dijiste que no pagas renta: {motivo}."
                           + (declaracion.SinRenta == "prestado" ? " Conviene tener por escrito el comodato (préstamo de uso) para acreditar el domicilio fiscal." : ""));
        }
        else if (motivo != null && dto.Arrendadores.Any(a => a.RentaDelAnio > 0))
        {
            dto.Avisos.Add($"Dijiste que {motivo}, pero hay rentas registradas: si son de otro local o sucursal, dime cuál es para separarlas.");
        }
        else if (dto.HayContabilidad && dto.Arrendadores.Count == 0)
        {
            dto.Avisos.Add("No hay rentas registradas (cuentas de arrendamiento con el RFC del arrendador). Si pagas renta, dime quién es tu arrendador o en qué cuenta la registras; si el local es tuyo, está en tu casa o es prestado, dilo para no volver a preguntarte.");
        }

        return dto;
    }

    public async Task<DeclaracionDeRentasDto> GuardarRentasAsync(Guid organizacionId, DeclaracionDeRentasDto entrada)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Subir);
        var limpia = Limpiar(entrada);
        var existente = await _declaraciones.FirstOrDefaultAsync(d => d.OrganizacionId == organizacionId);
        var json = System.Text.Json.JsonSerializer.Serialize(limpia);
        if (existente is null)
        {
            var nueva = new DeclaracionDeRentas(GuidGenerator.Create(), organizacionId);
            nueva.Cambiar(json);
            await _declaraciones.InsertAsync(nueva, autoSave: true);
        }
        else
        {
            existente.Cambiar(json);
            await _declaraciones.UpdateAsync(existente, autoSave: true);
        }

        return limpia;
    }

    public async Task<DeclaracionDeRentasDto> GetRentasDeclaradasAsync(Guid organizacionId)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        return await DeclaracionAsync(organizacionId);
    }

    private async Task<DeclaracionDeRentasDto> DeclaracionAsync(Guid organizacionId)
    {
        var d = await _declaraciones.FirstOrDefaultAsync(x => x.OrganizacionId == organizacionId);
        return d is null ? new DeclaracionDeRentasDto() : System.Text.Json.JsonSerializer.Deserialize<DeclaracionDeRentasDto>(d.Datos) ?? new DeclaracionDeRentasDto();
    }

    private static readonly System.Text.RegularExpressions.Regex FormatoDeRfc = new(@"^[A-ZÑ&]{3,4}\d{6}[A-Z0-9]{3}$");
    private static readonly System.Text.RegularExpressions.Regex FormatoDeCuenta = new(@"^\d{3}(\.\d{1,4}){0,3}$");

    /// <summary>Valida y normaliza lo que dijo el negocio: RFC, relación y motivo conocidos, cuentas con formato, textos cortos.</summary>
    public static DeclaracionDeRentasDto Limpiar(DeclaracionDeRentasDto e)
    {
        static string? Corto(string? s, int max) => string.IsNullOrWhiteSpace(s) ? null : s.Trim().Length > max ? s.Trim()[..max] : s.Trim();
        var sinRenta = Corto(e.SinRenta, 20)?.ToLowerInvariant();
        if (sinRenta is not (null or "propio" or "casa" or "prestado"))
        {
            throw new UserFriendlyException("El motivo de no pagar renta debe ser: propio, casa o prestado.");
        }

        var arrendadores = new List<ArrendadorDeclaradoDto>();
        foreach (var a in e.Arrendadores ?? [])
        {
            var rfc = (a.Rfc ?? "").Trim().ToUpperInvariant();
            if (!FormatoDeRfc.IsMatch(rfc))
            {
                throw new UserFriendlyException($"El RFC «{rfc}» no tiene el formato de un RFC.");
            }

            var relacion = Corto(a.Relacion, 20)?.ToLowerInvariant();
            if (relacion is not (null or "familiar" or "socio" or "grupo"))
            {
                throw new UserFriendlyException("La relación con el arrendador debe ser: familiar, socio o grupo.");
            }

            arrendadores.RemoveAll(x => x.Rfc == rfc);
            arrendadores.Add(new ArrendadorDeclaradoDto { Rfc = rfc, Nombre = Corto(a.Nombre, 200), Local = Corto(a.Local, 80), Relacion = relacion });
        }

        var cuentas = (e.Cuentas ?? []).Select(c => (c ?? "").Trim()).Where(c => c.Length > 0).Distinct().ToList();
        if (cuentas.FirstOrDefault(c => !FormatoDeCuenta.IsMatch(c)) is { } mala)
        {
            throw new UserFriendlyException($"La cuenta «{mala}» no tiene el formato de una cuenta contable (por ejemplo 603.45 o 603.99.01).");
        }

        if (arrendadores.Count > 50 || cuentas.Count > 20)
        {
            throw new UserFriendlyException("Son demasiados arrendadores o cuentas.");
        }

        return new DeclaracionDeRentasDto { SinRenta = sinRenta, Nota = Corto(e.Nota, 500), Arrendadores = arrendadores, Cuentas = cuentas };
    }

    /// <summary>El nombre de la cuenta en el código agrupador: la cuenta, su subcuenta de dos niveles o su rubro.</summary>
    private static string NombreDeCuenta(string cuenta)
    {
        var partes = cuenta.Split('.');
        return HojaContable.DelCatalogo(cuenta)?.Nombre
               ?? (partes.Length > 2 ? HojaContable.DelCatalogo($"{partes[0]}.{partes[1]}")?.Nombre : null)
               ?? HojaContable.DelCatalogo(HojaContable.Rubro(cuenta))?.Nombre ?? "";
    }

    // ------------------------------------------------------------------------------------------- precios

    public async Task<PreciosDto> GetPreciosAsync(Guid organizacionId, int anio, int mes, string? rfc, string? lado = null)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        Validar(anio, mes);
        rfc = string.IsNullOrWhiteSpace(rfc) ? null : rfc.Trim().ToUpperInvariant();
        var ventas = string.Equals(lado, "ventas", StringComparison.OrdinalIgnoreCase);
        // Lo que haya entrado y el vigilante aún no lea, se lee ya (para este cliente)
        await _lector.LeerPendientesAsync(organizacionId, 2000);

        var hasta = new DateOnly(anio, mes, DateTime.DaysInMonth(anio, mes));
        var desde = hasta.AddYears(-1).AddDays(1);
        var dto = new PreciosDto
        {
            Anio = anio, Mes = mes, Desde = desde.ToString("yyyy-MM-dd"), Hasta = hasta.ToString("yyyy-MM-dd"), Rfc = rfc,
            Lado = ventas ? "ventas" : "compras", MinimoDeClientes = AnalisisDePrecios.MinimoDeClientes,
        };

        // Compras: él es el receptor y la contraparte es el emisor (proveedor). Ventas: al revés (la contraparte es su cliente).
        var rfcCliente = await RfcDelClienteAsync(organizacionId);
        var propias = (await FilasAsync(r => r.OrganizacionId == organizacionId, desde, hasta))
            .Where(f => (ventas ? f.EmisorRfc : f.ReceptorRfc) == rfcCliente).Select(f => ALinea(f, ventas)).ToList();
        dto.HayRenglones = propias.Count > 0;
        if (!dto.HayRenglones)
        {
            dto.Avisos.Add(ventas
                ? "No hay conceptos de facturas emitidas en los últimos doce meses: los precios salen de los XML de las facturas de venta."
                : "No hay conceptos de facturas recibidas en los últimos doce meses: los precios salen de los XML de las facturas de compra.");
            return dto;
        }

        // La referencia: lo mismo de otros clientes del despacho (sus compras o sus ventas: el RFC que más aparece en sus
        // facturas es el suyo). Solo números, nunca quiénes.
        var claves = propias.Select(l => l.Clave).Distinct().ToList();
        var deOtros = await FilasAsync(r => r.OrganizacionId != organizacionId && claves.Contains(r.ClaveProdServ), desde, hasta);
        var principales = new Dictionary<Guid, string>();
        foreach (var org in deOtros.Select(f => f.Organizacion).Distinct())
        {
            principales[org] = await RfcPrincipalAsync(org);
        }

        var lineasDeOtros = deOtros.Where(f => principales.GetValueOrDefault(f.Organizacion) == (ventas ? f.EmisorRfc : f.ReceptorRfc))
            .Select(f => ALinea(f, ventas)).ToList();

        var productos = AnalisisDePrecios.Calcular(propias, lineasDeOtros);
        if (rfc != null)
        {
            productos = productos.Where(p => p.Proveedores.Any(x => x.Rfc == rfc)).ToList();
        }

        dto.ProductosRecortados = productos.Count > MaxProductos;
        dto.Productos = productos.Take(MaxProductos).Select(p => new ProductoCompradoDto
        {
            Clave = p.Clave, ClaveUnidad = p.ClaveUnidad, Unidad = p.Unidad, Descripcion = p.Descripcion, Cantidad = p.Cantidad, Total = p.Total,
            Promedio = p.Promedio, Minimo = p.Minimo, Maximo = p.Maximo, Primero = p.Primero, Ultimo = p.Ultimo,
            PrimeraFecha = p.PrimeraFecha.ToString("yyyy-MM-dd"), UltimaFecha = p.UltimaFecha.ToString("yyyy-MM-dd"),
            Variacion = p.Primero == 0 ? 0 : Math.Round((p.Ultimo - p.Primero) / p.Primero * 100, 1),
            // En ventas no hay «ahorro»: el más barato es el cliente al que le vende más barato
            AhorroPosible = ventas ? 0 : p.AhorroPosible,
            Proveedores = (ventas ? p.Proveedores.AsEnumerable().Reverse() : p.Proveedores).Select((x, i) => new PrecioDeProveedorDto
            {
                Rfc = x.Rfc, Nombre = x.Nombre, Cantidad = x.Cantidad, Total = x.Total, Promedio = x.Promedio, Ultimo = x.Ultimo,
                UltimaFecha = x.UltimaFecha.ToString("yyyy-MM-dd"), ElMejor = i == 0 && p.Proveedores.Count > 1,
            }).ToList(),
            Referencia = p.Referencia is { } r
                ? new ReferenciaDePrecioDto
                {
                    Clientes = r.Clientes, Mediana = r.Mediana, P25 = r.P25, P75 = r.P75,
                    Comparacion = p.Promedio > r.P75 ? "arriba" : p.Promedio < r.P25 ? "abajo" : "en_rango",
                }
                : null,
        }).ToList();
        dto.AhorroPosible = Math.Round(dto.Productos.Sum(p => p.AhorroPosible), 2);
        if (dto.Productos.All(p => p.Referencia == null))
        {
            dto.Avisos.Add($"Todavía no hay al menos {AnalisisDePrecios.MinimoDeClientes} clientes del despacho que {(ventas ? "vendan" : "compren")} estos productos: la referencia anónima aparecerá cuando los haya.");
        }

        return dto;
    }

    private sealed record Fila(Guid Organizacion, string EmisorRfc, string EmisorNombre, string ReceptorRfc, string ReceptorNombre, DateOnly Fecha,
        string Clave, string ClaveUnidad, string Unidad, string Descripcion, decimal Cantidad, decimal Precio);

    /// <summary>El renglón visto desde el cliente: en compras la contraparte es el emisor; en ventas, el receptor.</summary>
    private static AnalisisDePrecios.Linea ALinea(Fila f, bool ventas) => new(f.Organizacion, ventas ? f.ReceptorRfc : f.EmisorRfc,
        ventas ? f.ReceptorNombre : f.EmisorNombre, f.Fecha, f.Clave, f.ClaveUnidad, f.Unidad, f.Descripcion, f.Cantidad, f.Precio);

    /// <summary>Los conceptos de ingreso (I) del periodo, de facturas vigentes y no borradas.</summary>
    private async Task<List<Fila>> FilasAsync(System.Linq.Expressions.Expression<Func<RenglonDeCfdi, bool>> filtro, DateOnly desde, DateOnly hasta)
    {
        var docs = await _documentos.GetQueryableAsync();
        var q = from r in (await _renglones.GetQueryableAsync()).Where(filtro)
                join d in docs on r.DocumentoId equals d.Id
                where r.Fecha >= desde && r.Fecha <= hasta && r.TipoDeComprobante == "I" && (d.EstatusSat == null || d.EstatusSat != "Cancelado")
                select new
                {
                    r.OrganizacionId, r.EmisorRfc, r.EmisorNombre, r.ReceptorRfc, r.ReceptorNombre, r.Fecha, r.ClaveProdServ, r.ClaveUnidad, r.Unidad,
                    r.Descripcion, r.Cantidad, r.Importe, r.Descuento, r.TipoDeCambio,
                };
        var filas = await _ejecutor.ToListAsync(q.Take(100_000));
        return filas.Select(f => new Fila(f.OrganizacionId, f.EmisorRfc, f.EmisorNombre, f.ReceptorRfc, f.ReceptorNombre, f.Fecha, f.ClaveProdServ,
            f.ClaveUnidad, f.Unidad, f.Descripcion, f.Cantidad, f.Cantidad == 0 ? 0 : (f.Importe - f.Descuento) / f.Cantidad * f.TipoDeCambio)).ToList();
    }

    /// <summary>Facturas recibidas de los doce meses que terminan en el mes que podrían estar repetidas.</summary>
    private async Task<List<PosibleDuplicadoDto>> PosiblesDuplicadosAsync(Guid organizacionId, int anio, int mes)
    {
        await _lector.LeerPendientesAsync(organizacionId, 2000);
        var hasta = new DateOnly(anio, mes, DateTime.DaysInMonth(anio, mes));
        var desde = hasta.AddYears(-1).AddDays(1);
        var rfc = await RfcDelClienteAsync(organizacionId);
        if (rfc.Length == 0)
        {
            return [];
        }

        var docs = await _documentos.GetQueryableAsync();
        var q = from r in (await _renglones.GetQueryableAsync()).Where(r => r.OrganizacionId == organizacionId && r.ReceptorRfc == rfc)
                join d in docs on r.DocumentoId equals d.Id
                where r.Fecha >= desde && r.Fecha <= hasta && r.TipoDeComprobante == "I" && (d.EstatusSat == null || d.EstatusSat != "Cancelado")
                select new { r.DocumentoId, r.Uuid, r.EmisorRfc, r.EmisorNombre, r.Fecha, r.Importe, r.Descuento, r.TipoDeCambio };
        var filas = await _ejecutor.ToListAsync(q.Take(100_000));
        var facturas = filas.GroupBy(f => f.DocumentoId).Select(g => new AnalisisDeDuplicados.Factura(g.First().Uuid ?? "", g.First().EmisorRfc,
            g.First().EmisorNombre, g.First().Fecha, g.Sum(f => (f.Importe - f.Descuento) * (f.TipoDeCambio > 0 ? f.TipoDeCambio : 1))));
        return AnalisisDeDuplicados.Buscar(facturas).Take(30).Select(p => new PosibleDuplicadoDto
        {
            Rfc = p.Primera.EmisorRfc, Nombre = p.Primera.EmisorNombre.Length > 0 ? p.Primera.EmisorNombre : p.Primera.EmisorRfc,
            Importe = Math.Round(p.Primera.Importe, 2), Fecha1 = p.Primera.Fecha.ToString("yyyy-MM-dd"), Uuid1 = p.Primera.Uuid,
            Fecha2 = p.Segunda.Fecha.ToString("yyyy-MM-dd"), Uuid2 = p.Segunda.Uuid,
        }).ToList();
    }

    /// <summary>Seguros pagados en los doce meses que terminan en el mes (CFDI recibidos vigentes con clave 841315 o 841316).</summary>
    private async Task<List<SeguroPagadoDto>> SegurosAsync(Guid organizacionId, int anio, int mes)
    {
        var hasta = new DateOnly(anio, mes, DateTime.DaysInMonth(anio, mes));
        var desde = hasta.AddYears(-1).AddDays(1);
        var rfc = await RfcDelClienteAsync(organizacionId);
        if (rfc.Length == 0)
        {
            return [];
        }

        var docs = await _documentos.GetQueryableAsync();
        var q = from r in (await _renglones.GetQueryableAsync())
                    .Where(r => r.OrganizacionId == organizacionId && r.ReceptorRfc == rfc
                        && (r.ClaveProdServ.StartsWith("841315") || r.ClaveProdServ.StartsWith("841316")))
                join d in docs on r.DocumentoId equals d.Id
                where r.Fecha >= desde && r.Fecha <= hasta && r.TipoDeComprobante == "I" && (d.EstatusSat == null || d.EstatusSat != "Cancelado")
                select new { r.ClaveProdServ, r.EmisorRfc, r.EmisorNombre, r.Fecha, r.Uuid, r.Importe, r.Descuento, r.TipoDeCambio };
        var filas = await _ejecutor.ToListAsync(q.Take(10_000));
        return AnalisisDeSeguros.Calcular(filas.Select(x => new AnalisisDeSeguros.Renglon(x.ClaveProdServ, x.EmisorRfc, x.EmisorNombre, x.Fecha,
                x.Uuid ?? "", (x.Importe - x.Descuento) * (x.TipoDeCambio > 0 ? x.TipoDeCambio : 1))))
            .Select(s => new SeguroPagadoDto
            {
                Ramo = s.Ramo, Aseguradora = s.Aseguradora, Pagado = s.Pagado, Facturas = s.Facturas, UltimoPago = s.UltimoPago.ToString("yyyy-MM-dd"),
            }).ToList();
    }

    /// <summary>Gastos de los doce meses que terminan en el mes que se repiten cada mes con el mismo proveedor y casi por lo mismo.</summary>
    private async Task<List<GastoRecurrenteDto>> RecurrentesAsync(Guid organizacionId, int anio, int mes)
    {
        var hasta = new DateOnly(anio, mes, DateTime.DaysInMonth(anio, mes));
        var desde = hasta.AddYears(-1).AddDays(1);
        var rfc = await RfcDelClienteAsync(organizacionId);
        if (rfc.Length == 0)
        {
            return [];
        }

        var docs = await _documentos.GetQueryableAsync();
        var q = from r in (await _renglones.GetQueryableAsync()).Where(r => r.OrganizacionId == organizacionId && r.ReceptorRfc == rfc)
                join d in docs on r.DocumentoId equals d.Id
                where r.Fecha >= desde && r.Fecha <= hasta && r.TipoDeComprobante == "I" && (d.EstatusSat == null || d.EstatusSat != "Cancelado")
                select new { r.EmisorRfc, r.EmisorNombre, r.Fecha, r.Importe, r.Descuento, r.TipoDeCambio, r.Descripcion };
        var filas = await _ejecutor.ToListAsync(q.Take(100_000));
        var facturas = filas.Select(f => new AnalisisDeRecurrentes.Factura(f.EmisorRfc, f.EmisorNombre, f.Fecha,
            (f.Importe - f.Descuento) * (f.TipoDeCambio > 0 ? f.TipoDeCambio : 1), f.Descripcion));
        return AnalisisDeRecurrentes.Buscar(facturas).Take(30).Select(r => new GastoRecurrenteDto
        {
            Rfc = r.Rfc, Nombre = r.Nombre, Concepto = r.Concepto, Meses = r.Meses, ImporteTipico = r.ImporteTipico,
            TotalDelPeriodo = r.TotalDelPeriodo, PrimerMes = r.PrimerMes, UltimoMes = r.UltimoMes,
        }).ToList();
    }

    /// <summary>Compras y ventas en otra moneda de los doce meses que terminan en el mes, de los CFDI de ingreso vigentes.</summary>
    private async Task<MonedaExtranjeraDto?> MonedaExtranjeraAsync(Guid organizacionId, int anio, int mes)
    {
        // Lo que haya entrado y el vigilante aún no lea, se lee ya (como en Precios)
        await _lector.LeerPendientesAsync(organizacionId, 2000);
        var hasta = new DateOnly(anio, mes, DateTime.DaysInMonth(anio, mes));
        var desde = hasta.AddYears(-1).AddDays(1);
        var rfc = await RfcDelClienteAsync(organizacionId);
        if (rfc.Length == 0)
        {
            return null;
        }

        var docs = await _documentos.GetQueryableAsync();
        var q = from r in (await _renglones.GetQueryableAsync()).Where(r => r.OrganizacionId == organizacionId)
                join d in docs on r.DocumentoId equals d.Id
                where r.Fecha >= desde && r.Fecha <= hasta && r.TipoDeComprobante == "I" && (d.EstatusSat == null || d.EstatusSat != "Cancelado")
                select new { r.EmisorRfc, r.ReceptorRfc, r.Moneda, r.TipoDeCambio, r.Importe, r.Descuento };
        var filas = await _ejecutor.ToListAsync(q.Take(100_000));
        var renglones = filas.Where(f => f.EmisorRfc == rfc || f.ReceptorRfc == rfc)
            .Select(f => new AnalisisCambiario.Renglon(f.EmisorRfc == rfc, f.Moneda, f.Importe - f.Descuento, f.TipoDeCambio));
        if (AnalisisCambiario.Calcular(renglones) is not { } e)
        {
            return null;
        }

        return new MonedaExtranjeraDto
        {
            Desde = desde.ToString("yyyy-MM-dd"), Hasta = hasta.ToString("yyyy-MM-dd"), ComprasPesos = e.ComprasPesos, VentasPesos = e.VentasPesos,
            PorcentajeDeCompras = e.PorcentajeDeCompras, PorcentajeDeVentas = e.PorcentajeDeVentas,
            Monedas = e.Monedas.Select(m => new ExposicionPorMonedaDto
            {
                Moneda = m.Moneda, ComprasOriginal = m.ComprasOriginal, VentasOriginal = m.VentasOriginal, ComprasPesos = m.ComprasPesos,
                VentasPesos = m.VentasPesos, TipoDeCambioPromedio = m.TipoDeCambioPromedio, Posicion = m.Posicion, Sensibilidad = m.Sensibilidad,
            }).ToList(),
        };
    }

    /// <summary>El RFC del perfil del cliente; si no lo tiene, el que más aparece en sus facturas (es él).</summary>
    private async Task<string> RfcDelClienteAsync(Guid organizacionId)
    {
        var perfil = await _perfiles.GetAsync(organizacionId);
        var rfc = perfil.Campos.FirstOrDefault(c => c.Clave == CamposDelPerfil.Rfc)?.Valor?.Trim().ToUpperInvariant();
        return !string.IsNullOrWhiteSpace(rfc) ? rfc : await RfcPrincipalAsync(organizacionId);
    }

    private async Task<string> RfcPrincipalAsync(Guid organizacionId)
    {
        var q = (await _renglones.GetQueryableAsync()).Where(r => r.OrganizacionId == organizacionId);
        var emisores = await _ejecutor.ToListAsync(q.GroupBy(r => new { r.DocumentoId, r.EmisorRfc }).Select(g => g.Key.EmisorRfc));
        var receptores = await _ejecutor.ToListAsync(q.GroupBy(r => new { r.DocumentoId, r.ReceptorRfc }).Select(g => g.Key.ReceptorRfc));
        return emisores.Concat(receptores).GroupBy(x => x).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault() ?? "";
    }

    // ------------------------------------------------------------------------------------------- ayudas

    private async Task<(HojaContable.Libro Libro, Dictionary<string, AnalisisDeProveedores.Calculo> Calculos)> CalcularAsync(Guid organizacionId, int anio, int mes)
    {
        var libro = await _hoja.LibroAsync(organizacionId, anio, mes);
        var polizas = libro.Movimientos.GroupBy(m => m.Poliza).Select(g => new AnalisisDeProveedores.PolizaDelLibro(g.First().Clave, g.Key));
        return (libro, AnalisisDeProveedores.Calcular(polizas, anio, mes, HojaContable.NombreDelTercero));
    }

    private T Resumen<T>(T dto, AnalisisDeProveedores.Calculo c, decimal total) where T : ProveedorResumenDto
    {
        dto.Rfc = c.Rfc;
        dto.Nombre = c.Nombre.Length > 0 ? c.Nombre : c.Rfc;
        dto.ComprasDelAnio = c.ComprasDelAnio;
        dto.Saldo = c.Saldo;
        dto.Concentracion = total == 0 ? 0 : Math.Round(c.ComprasDelAnio / total * 100, 1);
        dto.Tipo = c.Tipo;
        dto.TipoNombre = AnalisisDeProveedores.Tipos[c.Tipo].Nombre;
        dto.Mezcla = Mezcla(c.PorTipo, c.CuentasPorTipo);
        dto.DiasPromedioDePago = c.DiasPromedioDePago;
        dto.PorcentajeACredito = c.PorcentajeACredito;
        if (_lista.Buscar(c.Rfc) is { } r)
        {
            dto.Situacion69B = r.Situacion;
            dto.Nivel69B = ListaSat69B.Significado(r.Situacion).Nivel;
        }

        return dto;
    }

    /// <summary>El reparto de lo comprado por tipo, en % (los tipos sin compra no salen).</summary>
    internal static List<Entes.ParteDeLaMezclaDto> Mezcla(IReadOnlyDictionary<string, decimal> porTipo,
        IReadOnlyDictionary<string, HashSet<string>>? cuentasPorTipo = null)
    {
        var total = porTipo.Values.Where(v => v > 0).Sum();
        return total == 0 ? [] : porTipo.Where(x => x.Value > 0).OrderByDescending(x => x.Value)
            .Select(x =>
            {
                var trato = Entes.TratoFiscal.De(x.Key);
                return new Entes.ParteDeLaMezclaDto
                {
                    Tipo = x.Key,
                    Nombre = AnalisisDeProveedores.Tipos.TryGetValue(x.Key, out var t) ? t.Nombre : x.Key,
                    Porcentaje = Math.Round(x.Value / total * 100, 1),
                    Importe = Math.Round(x.Value, 2),
                    Cuentas = cuentasPorTipo?.GetValueOrDefault(x.Key)?.OrderBy(c => c, StringComparer.Ordinal)
                        .Select(c => $"{c} {HojaContable.DelCatalogo(c)?.Nombre ?? HojaContable.DelCatalogo(HojaContable.Rubro(c))?.Nombre}".Trim())
                        .ToList() ?? [],
                    Isr = trato.Isr, Iva = trato.Iva, Fundamento = trato.Fundamento,
                };
            }).ToList();
    }

    /// <summary>HHI, principal, cinco principales y Pareto ABC; <paramref name="ponerClase"/> marca la clase de cada uno.</summary>
    private static DependenciaDto? Dependencia(IEnumerable<(string Rfc, string Nombre, decimal Importe)> partes, Action<string, string> ponerClase)
    {
        var lista = partes.ToList();
        if (AnalisisDeConcentracion.Calcular(lista.Select(p => (p.Rfc, p.Importe))) is not { } r)
        {
            return null;
        }

        foreach (var (rfc, clase) in r.Clases)
        {
            ponerClase(rfc, clase);
        }

        return new DependenciaDto
        {
            Hhi = r.Hhi, Nivel = r.Nivel, Equivale = r.Equivale, Principal = r.Principal, Cinco = r.Cinco, Cuantos = r.Cuantos,
            PrincipalNombre = lista.Where(p => p.Importe > 0).MaxBy(p => p.Importe).Nombre,
            ClaseA = r.Clases.Values.Count(c => c == "A"), ClaseB = r.Clases.Values.Count(c => c == "B"), ClaseC = r.Clases.Values.Count(c => c == "C"),
        };
    }

    private ListaSatDto Lista() => new() { Disponible = _lista.Disponible, Corte = _lista.Corte, Pagina = ListaSat69B.Pagina };

    private static void Validar(int anio, int mes)
    {
        if (mes is < 1 or > 12 || anio is < 2000 or > 2100)
        {
            throw new UserFriendlyException("Periodo no válido.");
        }
    }
}
