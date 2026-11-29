using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AuxiliarContable.Autorizacion;
using AuxiliarContable.Concentrado;
using AuxiliarContable.Documentos;
using AuxiliarContable.Organizaciones;
using AuxiliarContable.Proveedores;
using Microsoft.AspNetCore.Authorization;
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

    public MiNegocioAppService(Autorizador autorizador, HojaContable hoja, ListaSat69B lista, IRepository<Documento, Guid> documentos,
        IAsyncQueryableExecuter ejecutor)
    {
        _autorizador = autorizador;
        _hoja = hoja;
        _lista = lista;
        _documentos = documentos;
        _ejecutor = ejecutor;
    }

    // ------------------------------------------------------------------------------------------- balance

    public async Task<BalanceGeneralDto> GetBalanceAsync(Guid organizacionId, int anio, int mes)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        Validar(anio, mes);
        var libro = await _hoja.LibroAsync(organizacionId, anio, mes);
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
        var delEjercicio = Resultado(c => c >= anio * 100 + 1);
        var anteriores = Resultado(c => c < anio * 100 + 1)
                         + Math.Round(libro.Apertura.Where(a => a.Cuenta.Length > 0 && "4567".Contains(a.Cuenta[0])).Sum(a => a.Acreedor - a.Deudor), 2);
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

        return dto;
    }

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
        dto.DiasPromedioDePago = c.DiasPromedioDePago;
        dto.PorcentajeACredito = c.PorcentajeACredito;
        if (_lista.Buscar(c.Rfc) is { } r)
        {
            dto.Situacion69B = r.Situacion;
            dto.Nivel69B = ListaSat69B.Significado(r.Situacion).Nivel;
        }

        return dto;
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
