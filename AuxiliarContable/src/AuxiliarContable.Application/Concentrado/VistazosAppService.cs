using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AuxiliarContable.Autorizacion;
using AuxiliarContable.Organizaciones;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;

namespace AuxiliarContable.Concentrado;

/// <summary>Ver <see cref="IVistazosAppService"/>.</summary>
[Authorize]
public class VistazosAppService : AuxiliarContableAppService, IVistazosAppService
{
    private readonly Autorizador _autorizador;
    private readonly HojaContable _hoja;
    private readonly IRepository<VistazoElegido, Guid> _elegidos;

    public VistazosAppService(Autorizador autorizador, HojaContable hoja, IRepository<VistazoElegido, Guid> elegidos)
    {
        _autorizador = autorizador;
        _hoja = hoja;
        _elegidos = elegidos;
    }

    public async Task<VistazoRapidoDto> GetAsync(Guid organizacionId, int anio, int mes)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        Validar(anio, mes);
        return await ArmarAsync(organizacionId, anio, mes);
    }

    public Task<List<GrupoDeVistazosDto>> GetCatalogoAsync()
    {
        static VistazoDelCatalogoDto Dto(CatalogoDeVistazos.Vistazo v) => new() { Clave = v.Clave, Nombre = v.Nombre, Explicacion = v.Explicacion };
        var temas = CatalogoDeVistazos.Temas.GroupBy(t => t.Grupo).Select(g => new GrupoDeVistazosDto { Grupo = g.Key, Vistazos = g.Select(Dto).ToList() });
        var cuentas = CatalogoDeVistazos.DeCuentas().GroupBy(v => v.Explicacion)
            .Select(g => new GrupoDeVistazosDto { Grupo = CatalogoDeVistazos.Cuentas, Seccion = g.Key, Vistazos = g.Select(Dto).ToList() });
        return Task.FromResult(temas.Concat(cuentas).ToList());
    }

    public async Task<VistazoRapidoDto> AgregarAsync(Guid organizacionId, int anio, int mes, string clave)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Subir);
        Validar(anio, mes);
        if (CatalogoDeVistazos.Buscar(clave ?? "") is null)
        {
            throw new UserFriendlyException("Ese vistazo no está en el catálogo.");
        }

        var actuales = await ElegidosAsync(organizacionId);
        if (actuales.Contains(clave!))
        {
            return await ArmarAsync(organizacionId, anio, mes);
        }

        if (actuales.Count >= VistazoElegido.MaxPorCliente)
        {
            throw new UserFriendlyException($"Ya tienes {VistazoElegido.MaxPorCliente} vistazos: quita alguno antes de agregar otro.");
        }

        await GuardarAsync(organizacionId, [.. actuales, clave!]);
        return await ArmarAsync(organizacionId, anio, mes);
    }

    public async Task<VistazoRapidoDto> QuitarAsync(Guid organizacionId, int anio, int mes, string clave)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Subir);
        Validar(anio, mes);
        var actuales = await ElegidosAsync(organizacionId);
        await GuardarAsync(organizacionId, actuales.Where(c => c != clave).ToList());
        return await ArmarAsync(organizacionId, anio, mes);
    }

    /// <summary>Los elegidos o, si no ha elegido nada, los de siempre (al primer cambio quedan como suyos).</summary>
    private async Task<List<string>> ElegidosAsync(Guid organizacionId)
    {
        var filas = await _elegidos.GetListAsync(v => v.OrganizacionId == organizacionId);
        return filas.Count == 0 ? [.. CatalogoDeVistazos.PorOmision] : filas.OrderBy(v => v.Orden).Select(v => v.Clave).ToList();
    }

    private async Task GuardarAsync(Guid organizacionId, List<string> claves)
    {
        await _elegidos.DeleteAsync(v => v.OrganizacionId == organizacionId, autoSave: true);
        // Una marca vacía si quitó todos: así no regresan los de siempre
        var lista = claves.Count == 0 ? [Ninguno] : claves;
        await _elegidos.InsertManyAsync(lista.Select((c, i) => new VistazoElegido(GuidGenerator.Create(), organizacionId, c, i)), autoSave: true);
    }

    private const string Ninguno = "-";

    private async Task<VistazoRapidoDto> ArmarAsync(Guid organizacionId, int anio, int mes)
    {
        var libro = await _hoja.LibroAsync(organizacionId, anio, mes);
        var clave = anio * 100 + mes;
        var inicioDelAnio = anio * 100 + 1;
        var filas = await _elegidos.GetListAsync(v => v.OrganizacionId == organizacionId);
        var elegidos = filas.Count == 0 ? [.. CatalogoDeVistazos.PorOmision] : filas.OrderBy(v => v.Orden).Select(v => v.Clave).Where(c => c != Ninguno).ToList();

        // Lo de cada cuenta: saldo (deudor +) al cierre del mes anterior, cargos y abonos del mes; en resultados, del año
        var apertura = libro.Apertura.Where(a => a.Cuenta.Length > 0).Select(a => (Cuenta: a.Cuenta, Clave: libro.ClaveApertura ?? clave, Debe: a.Deudor, Haber: a.Acreedor));
        var movimientos = libro.Movimientos.Select(m => (Cuenta: m.M.Cuenta, m.Clave, Debe: m.M.Debe, Haber: m.M.Haber));
        var todo = apertura.Concat(movimientos).ToList();

        (decimal Antes, decimal Cargos, decimal Abonos) Sumas(Func<string, int> signo, bool delAnio)
        {
            decimal antes = 0, cargos = 0, abonos = 0;
            foreach (var x in todo)
            {
                var s = signo(x.Cuenta);
                if (s == 0 || (delAnio && x.Clave < inicioDelAnio))
                {
                    continue;
                }

                if (x.Clave < clave)
                {
                    antes += s * (x.Debe - x.Haber);
                }
                else if (x.Clave == clave)
                {
                    cargos += s * x.Debe;
                    abonos += s * x.Haber;
                }
            }

            return (antes, cargos, abonos);
        }

        var dto = new VistazoRapidoDto
        {
            Anio = anio, Mes = mes, HayContabilidad = libro.Meses > 0, PorOmision = filas.Count == 0,
            PuedeElegir = (await _autorizador.QuienMiraAsync()).Puede(organizacionId, AccionEnOrganizacion.Subir),
            Maximo = VistazoElegido.MaxPorCliente,
        };
        dto.Avisos.AddRange(libro.Avisos);

        var (aA, aC, aB) = Sumas(c => c.StartsWith('1') ? 1 : 0, false);
        var (pA, pC, pB) = Sumas(c => c.StartsWith('2') ? 1 : 0, false);
        (dto.LoQueTienesAntes, dto.LoQueTienes) = (Math.Round(aA, 2), Math.Round(aA + aC - aB, 2));
        (dto.LoQueDebesAntes, dto.LoQueDebes) = (Math.Round(-pA, 2), Math.Round(-(pA + pC - pB), 2));

        foreach (var c in elegidos)
        {
            if (CatalogoDeVistazos.Buscar(c) is not { } v)
            {
                continue;      // salió del catálogo
            }

            int Signo(string cuenta)
            {
                foreach (var p in v.Prefijos)
                {
                    var resta = p.StartsWith('-');
                    var pre = resta ? p[1..] : p;
                    if (cuenta == pre || cuenta.StartsWith(pre + ".", StringComparison.Ordinal) || (pre.Length == 3 && cuenta.Length > 3 && cuenta.StartsWith(pre, StringComparison.Ordinal) && cuenta[3] == '.'))
                    {
                        return resta ? -1 : 1;
                    }
                }

                return 0;
            }

            var (antes, cargos, abonos) = Sumas(Signo, v.DelAnio);
            var sentido = v.Deudora ? 1 : -1;     // en su sentido normal: positivo es lo esperado
            dto.Vistazos.Add(new VistazoDto
            {
                Clave = v.Clave, Nombre = v.Nombre, Grupo = v.Grupo, Explicacion = v.Explicacion,
                SaldoAnterior = Math.Round(sentido * antes, 2),
                Saldo = Math.Round(sentido * (antes + cargos - abonos), 2),
                Aumentos = Math.Round(v.Deudora ? cargos : abonos, 2),
                Disminuciones = Math.Round(v.Deudora ? abonos : cargos, 2),
                Cuentas = v.Prefijos.Where(p => !p.StartsWith('-')).ToList(),
            });
        }

        return dto;
    }

    private static void Validar(int anio, int mes)
    {
        if (anio < 2000 || anio > 2100 || mes is < 1 or > 12)
        {
            throw new UserFriendlyException("El mes no es válido.");
        }
    }
}
