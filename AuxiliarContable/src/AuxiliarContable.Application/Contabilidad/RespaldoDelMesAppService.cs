using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AuxiliarContable.Autorizacion;
using AuxiliarContable.Concentrado;
using AuxiliarContable.Exportaciones;
using AuxiliarContable.Organizaciones;
using AuxiliarContable.PerfilesFiscales;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Content;
using Volo.Abp.Domain.Repositories;

namespace AuxiliarContable.Contabilidad;

/// <summary>Ver <see cref="IRespaldoDelMesAppService"/>.</summary>
[Authorize]
public class RespaldoDelMesAppService : AuxiliarContableAppService, IRespaldoDelMesAppService
{
    private readonly Autorizador _autorizador;
    private readonly HojaContable _hoja;
    private readonly IRepository<Organizacion, Guid> _organizaciones;
    private readonly IRepository<PerfilFiscal, Guid> _perfiles;
    private readonly IRepository<ConciliacionBancaria, Guid> _conciliaciones;
    private readonly MiNegocio.IMiNegocioAppService _negocio;

    public RespaldoDelMesAppService(Autorizador autorizador, HojaContable hoja, IRepository<Organizacion, Guid> organizaciones,
        IRepository<PerfilFiscal, Guid> perfiles, IRepository<ConciliacionBancaria, Guid> conciliaciones, MiNegocio.IMiNegocioAppService negocio)
    {
        _conciliaciones = conciliaciones;
        _negocio = negocio;
        _autorizador = autorizador;
        _hoja = hoja;
        _organizaciones = organizaciones;
        _perfiles = perfiles;
    }

    public async Task<IRemoteStreamContent> GetExcelAsync(Guid organizacionId, int anio, int mes)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        if (!(await _autorizador.QuienMiraAsync()).Equipo)
        {
            throw new AbpAuthorizationException("El respaldo del mes es del despacho.");
        }

        if (anio < 2000 || anio > 2100 || mes is < 1 or > 12)
        {
            throw new UserFriendlyException("El mes no es válido.");
        }

        var datos = await DatosAsync(organizacionId, anio, mes);
        var bytes = RespaldoDelMes.Armar(datos);
        return new RemoteStreamContent(new MemoryStream(bytes),
            LibroExcel.NombreDeArchivo("Respaldo", datos.Cliente, $"{anio}-{mes:00}"),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
    }

    /// <summary>Las pólizas del mes y el saldo de cada cuenta al cierre del mes anterior (apertura y meses anteriores).</summary>
    internal async Task<RespaldoDelMes.Datos> DatosAsync(Guid organizacionId, int anio, int mes)
    {
        var clave = anio * 100 + mes;
        var libro = await _hoja.LibroAsync(organizacionId, anio, mes);
        var polizas = libro.Movimientos.Where(m => m.Clave == clave).Select(m => m.Poliza).Distinct().ToList();

        var saldos = new Dictionary<string, decimal>(StringComparer.Ordinal);
        var nombres = new Dictionary<string, string>(StringComparer.Ordinal);
        // Las cuentas de resultados empiezan cada ejercicio en cero: lo de años anteriores va a resultados de ejercicios
        // anteriores (304), así la balanza sigue cuadrando y sus saldos son los del ejercicio.
        void Suma(string cuenta, decimal importe, int anioDelImporte)
        {
            var c = MiNegocio.EstadoDeResultados.EsDeResultados(cuenta) && anioDelImporte < anio ? CuentaDeAnteriores : cuenta;
            saldos[c] = saldos.GetValueOrDefault(c) + importe;
        }

        foreach (var a in libro.Apertura.Where(a => a.Cuenta.Length > 0))
        {
            Suma(a.Cuenta, a.Deudor - a.Acreedor, (libro.ClaveApertura ?? clave) / 100);
        }

        foreach (var m in libro.Movimientos)
        {
            if (m.Clave < clave)
            {
                Suma(m.M.Cuenta, m.M.Debe - m.M.Haber, m.Clave / 100);
            }

            if (m.M.Nombre.Length > 0)
            {
                nombres.TryAdd(m.M.Cuenta, m.M.Nombre);
            }
        }

        var delMes = polizas.SelectMany(p => p.Movimientos).Select(m => m.Cuenta).Where(c => c.Length > 0);
        var cuentas = saldos.Keys.Concat(delMes).Distinct(StringComparer.Ordinal)
            .Select(c => new RespaldoDelMes.CuentaInicial(c,
                HojaContable.DelCatalogo(c)?.Nombre ?? nombres.GetValueOrDefault(c) ?? c,
                Math.Round(saldos.GetValueOrDefault(c), 2),
                HojaContable.DelCatalogo(HojaContable.Rubro(c))?.Naturaleza ?? (c.Length > 0 && c[0] is '1' or '5' or '6' ? "D" : "A")))
            .ToList();

        var org = await _organizaciones.GetAsync(organizacionId);
        var perfil = await _perfiles.FirstOrDefaultAsync(p => p.OrganizacionId == organizacionId);
        var avisos = libro.Avisos.ToList();
        if (polizas.Count == 0)
        {
            avisos.Add("No hay pólizas de este mes: genéralas en la Mesa de trabajo (o espera a que la contabilidad se ponga al día).");
        }

        if (libro.ClaveApertura == null && libro.Meses > 0)
        {
            avisos.Add("No hay saldos de apertura: los saldos iniciales solo traen lo registrado en la plataforma.");
        }

        List<MiNegocio.NotaDto>? notas = null;
        try
        {
            notas = (await _negocio.GetNotasAsync(organizacionId, anio, mes)).Notas;
        }
        catch (Exception ex) when (ex is not AbpAuthorizationException)
        {
            avisos.Add("Las notas no se pudieron armar: " + ex.Message);
        }

        var guardada = await _conciliaciones.FirstOrDefaultAsync(c => c.OrganizacionId == organizacionId && c.Anio == anio && c.Mes == mes);
        var conciliacion = guardada is null || string.IsNullOrWhiteSpace(guardada.Resultado) ? null
            : System.Text.Json.JsonSerializer.Deserialize<MotorFiscal.ResultadoDeConciliacion>(guardada.Resultado);
        if (conciliacion is null)
        {
            avisos.Add("Este mes no tiene conciliación bancaria guardada: concílialo en «Conciliación mensual» o «Cierre del mes».");
        }

        return new RespaldoDelMes.Datos(org.Nombre, perfil?.Dato(CamposDelPerfil.Rfc)?.Valor, anio, mes, polizas, cuentas, avisos, notas, conciliacion);
    }

    /// <summary>Resultado de ejercicios anteriores: donde quedan las cuentas de resultados de años pasados.</summary>
    public const string CuentaDeAnteriores = "304.01";
}
