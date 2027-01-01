using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using AuxiliarContable.Autorizacion;
using AuxiliarContable.Conversaciones;
using AuxiliarContable.Credenciales;
using AuxiliarContable.Documentos;
using AuxiliarContable.Organizaciones;
using AuxiliarContable.Proveedores;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Repositories;

namespace AuxiliarContable.Contabilidad;

/// <summary>Ver <see cref="IDescargasDelClienteAppService"/>.</summary>
[Authorize]
public class DescargasDelClienteAppService : AuxiliarContableAppService, IDescargasDelClienteAppService
{
    private static readonly CultureInfo Mx = CultureInfo.GetCultureInfo("es-MX");

    private readonly Autorizador _autorizador;
    private readonly IRepository<Documento, Guid> _documentos;
    private readonly IRepository<RenglonDeCfdi, Guid> _renglones;
    private readonly IRepository<Solicitud, Guid> _solicitudes;
    private readonly IRepository<SolicitudDeDescargaMasiva, Guid> _masivas;
    private readonly IRepository<CredencialesDelCliente, Guid> _credenciales;
    private readonly ICredencialesAppService _servicioDeCredenciales;
    private readonly DescargadorMasivo _masiva;
    private readonly CalculadoraDeImpuestos _calculadora;

    public DescargasDelClienteAppService(
        Autorizador autorizador,
        IRepository<Documento, Guid> documentos,
        IRepository<RenglonDeCfdi, Guid> renglones,
        IRepository<Solicitud, Guid> solicitudes,
        IRepository<SolicitudDeDescargaMasiva, Guid> masivas,
        IRepository<CredencialesDelCliente, Guid> credenciales,
        ICredencialesAppService servicioDeCredenciales,
        DescargadorMasivo masiva,
        CalculadoraDeImpuestos calculadora)
    {
        _autorizador = autorizador;
        _documentos = documentos;
        _renglones = renglones;
        _solicitudes = solicitudes;
        _masivas = masivas;
        _credenciales = credenciales;
        _servicioDeCredenciales = servicioDeCredenciales;
        _masiva = masiva;
        _calculadora = calculadora;
    }

    public async Task<DescargasDelClienteDto> GetAsync(Guid organizacionId, int anio)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        ValidarAnio(anio);
        return await DescribirAsync(organizacionId, anio, null);
    }

    public async Task<DescargasDelClienteDto> PedirAlDespachoAsync(Guid organizacionId, PedidoDeDescargaDto input)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Subir);
        var rango = Rango(input);
        var contrasena = input.Contrasena?.Trim();
        var c = await _credenciales.FirstOrDefaultAsync(x => x.OrganizacionId == organizacionId);
        if (!string.IsNullOrEmpty(contrasena))
        {
            if (!input.Consentimiento)
            {
                throw new UserFriendlyException("Marca que autorizas al despacho a guardar tu contraseña del SAT y usarla para bajar tus facturas.");
            }

            try
            {
                await _servicioDeCredenciales.GuardarCiecAsync(organizacionId,
                    new GuardarCiecDto { Rfc = input.Rfc ?? "", Contrasena = contrasena, Consentimiento = true });
            }
            catch (AbpAuthorizationException)
            {
                throw new UserFriendlyException("Solo el titular de la cuenta puede guardar la contraseña del SAT. Pídele que la ponga aquí o en «Datos y accesos › Contraseñas».");
            }
        }
        else if (c is not { TieneCiec: true })
        {
            throw new UserFriendlyException("Escribe tu RFC y tu contraseña del SAT para que el despacho pueda entrar al portal.");
        }

        var nota = string.IsNullOrWhiteSpace(input.Nota) ? "" : " Nota del cliente: " + input.Nota.Trim();
        var texto = $"Bajar del portal del SAT las {QueBajar(input)} {rango.Texto} con el Descargador 1 (la contraseña del SAT está en Contraseñas).{nota}";
        if (texto.Length > SolicitudConsts.MaxTextoLength)
        {
            texto = texto[..SolicitudConsts.MaxTextoLength];
        }

        await _solicitudes.InsertAsync(new Solicitud(GuidGenerator.Create(), organizacionId, SentidoDeSolicitud.AlDespacho,
            TipoDeSolicitud.DescargaDelSat, texto, null), autoSave: true);
        return await DescribirAsync(organizacionId, input.Anio,
            $"Listo: el despacho va a bajar las {QueBajar(input)} {rango.Texto}. Cuando entren las ves aquí abajo; las que ya tenías no se duplican.");
    }

    public async Task<DescargasDelClienteDto> DescargarAhoraAsync(Guid organizacionId, PedidoDeDescargaDto input)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Subir);
        var rango = Rango(input);
        if (!_masiva.EstaConfigurado)
        {
            throw new UserFriendlyException("La descarga automática no está encendida todavía. Usa el Descargador SAT y el despacho las baja.");
        }

        if (await _masiva.ProblemaConLaEfirmaAsync(organizacionId) is { } problema)
        {
            throw new UserFriendlyException(ParaElCliente(problema));
        }

        List<SolicitudDeDescargaMasiva> hechas;
        try
        {
            hechas = input.DiaDesde is { } d1 && input.DiaHasta is { } d2
                ? await _masiva.PedirDiasAsync(organizacionId, input.Anio, input.Mes, d1, d2, input.Emitidas, input.Recibidas)
                : await _masiva.PedirAsync(organizacionId, input.Anio, input.Mes, input.Emitidas, input.Recibidas, automatica: false);
        }
        catch (DescargaMasivaNoDisponibleException ex)
        {
            Logger.LogInformation("La descarga masiva del SAT no respondió: {Mensaje}", ex.Message);
            throw new UserFriendlyException("El SAT no responde en este momento. Intenta de nuevo en unos minutos.");
        }

        var aviso = hechas.All(s => s.Estado == EstadoDeDescargaMasiva.SinFacturas)
            ? $"El SAT dice que no hay facturas {rango.Texto}."
            : hechas.Any(s => s.Estado == EstadoDeDescargaMasiva.Rechazada)
                ? "El SAT no aceptó la descarga: " + hechas.First(s => s.Estado == EstadoDeDescargaMasiva.Rechazada).Mensaje
                : $"Se pidieron al SAT las {QueBajar(input)} {rango.Texto}. El SAT las arma en unos minutos (a veces horas) y entran solas; las que ya tenías no se duplican.";
        return await DescribirAsync(organizacionId, input.Anio, aviso);
    }

    public async Task<DescargasDelClienteDto> RevisarAsync(Guid organizacionId, int anio)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Subir);
        ValidarAnio(anio);
        string? aviso = null;
        if (_masiva.EstaConfigurado)
        {
            var v = await _masiva.AvanzarAsync(organizacionId);
            aviso = v.SatSinResponder ? "El SAT no respondió: se vuelve a intentar solo en unos minutos."
                : v.Revisadas == 0 ? "No hay descargas en proceso."
                : v.Nuevas > 0 ? $"Llegaron {v.Nuevas} facturas nuevas."
                : "El SAT todavía las está armando.";
        }

        return await DescribirAsync(organizacionId, anio, aviso);
    }

    /// <summary>Del día al día (o el mes entero) y cómo se dice.</summary>
    public static (DateTime Desde, DateTime Hasta, string Texto) Rango(PedidoDeDescargaDto input)
    {
        ValidarAnio(input.Anio);
        if (input.Mes is < 1 or > 12)
        {
            throw new UserFriendlyException("Elige el mes.");
        }

        if (!input.Emitidas && !input.Recibidas)
        {
            throw new UserFriendlyException("Elige emitidas, recibidas o las dos.");
        }

        var nombreDelMes = Mx.DateTimeFormat.GetMonthName(input.Mes);
        if (input.DiaDesde is null && input.DiaHasta is null)
        {
            var inicio = new DateTime(input.Anio, input.Mes, 1);
            return (inicio, inicio.AddMonths(1).AddDays(-1), $"de {nombreDelMes} de {input.Anio}");
        }

        var dias = DateTime.DaysInMonth(input.Anio, input.Mes);
        var d1 = input.DiaDesde ?? 1;
        var d2 = input.DiaHasta ?? dias;
        if (d1 < 1 || d2 > dias || d1 > d2)
        {
            throw new UserFriendlyException($"Los días de {nombreDelMes} van del 1 al {dias} y el primero no puede ser después del último.");
        }

        var texto = d1 == d2 ? $"del {d1} de {nombreDelMes} de {input.Anio}" : $"del {d1} al {d2} de {nombreDelMes} de {input.Anio}";
        return (new DateTime(input.Anio, input.Mes, d1), new DateTime(input.Anio, input.Mes, d2), texto);
    }

    public static string QueBajar(PedidoDeDescargaDto input) =>
        input.Emitidas && input.Recibidas ? "facturas emitidas y recibidas" : input.Emitidas ? "facturas emitidas" : "facturas recibidas";

    /// <summary>Los avisos de la e.firma están escritos para el despacho («el cliente…»); aquí se le habla al cliente.</summary>
    public static string ParaElCliente(string problema) => problema switch
    {
        _ when problema.Contains("no tiene su e.firma", StringComparison.OrdinalIgnoreCase) =>
            "Para que se bajen solas falta tu e.firma en «Datos y accesos › Contraseñas». Mientras, usa el Descargador SAT.",
        _ when problema.Contains("consentimiento", StringComparison.OrdinalIgnoreCase) =>
            "Falta tu autorización para que el despacho use tu e.firma: dala en «Datos y accesos › Contraseñas».",
        _ when problema.Contains("venció", StringComparison.OrdinalIgnoreCase) =>
            "Tu e.firma ya venció: sube la nueva en «Datos y accesos › Contraseñas».",
        _ when problema.Contains("otro RFC", StringComparison.OrdinalIgnoreCase) =>
            "La e.firma guardada es de otro RFC: revisa «Datos y accesos › Contraseñas».",
        _ when problema.Contains("RFC", StringComparison.OrdinalIgnoreCase) =>
            "Falta tu RFC en tu perfil fiscal («Datos y accesos»).",
        _ => problema,
    };

    private static void ValidarAnio(int anio)
    {
        if (anio < 2014 || anio > DateTime.UtcNow.Year + 1)
        {
            throw new UserFriendlyException("Elige un año válido.");
        }
    }

    private async Task<DescargasDelClienteDto> DescribirAsync(Guid organizacionId, int anio, string? aviso)
    {
        var c = await _credenciales.FirstOrDefaultAsync(x => x.OrganizacionId == organizacionId);
        var problema = _masiva.EstaConfigurado ? await _masiva.ProblemaConLaEfirmaAsync(organizacionId) : "La descarga automática no está encendida todavía.";
        var rfc = (await _calculadora.PerfilAsync(organizacionId)).Rfc;

        var desde = new DateTime(anio, 1, 1);
        var hasta = desde.AddYears(1);
        var facturas = await _documentos.GetListAsync(d => d.OrganizacionId == organizacionId && d.Tipo == TipoDeDocumento.Cfdi
            && d.TipoMime == DetectorDeDocumento.Xml && !d.XmlDanado
            && ((d.FechaDelDocumento != null && d.FechaDelDocumento >= desde && d.FechaDelDocumento < hasta)
                || (d.FechaDelDocumento == null && d.CreationTime >= desde && d.CreationTime < hasta)));
        var ids = facturas.Select(d => d.Id).ToList();
        var emisores = new Dictionary<Guid, string>();
        if (ids.Count > 0)
        {
            var pares = await AsyncExecuter.ToListAsync((await _renglones.GetQueryableAsync())
                .Where(r => r.OrganizacionId == organizacionId && ids.Contains(r.DocumentoId))
                .Select(r => new { r.DocumentoId, r.EmisorRfc })
                .Distinct());
            foreach (var p in pares)
            {
                emisores.TryAdd(p.DocumentoId, p.EmisorRfc);
            }
        }

        var meses = Enumerable.Range(1, 12).Select(m =>
        {
            var delMes = facturas.Where(d => (d.FechaDelDocumento ?? d.CreationTime).Month == m).ToList();
            var emitidas = 0;
            var recibidas = 0;
            var sinLeer = 0;
            foreach (var d in delMes)
            {
                if (!emisores.TryGetValue(d.Id, out var emisor) || rfc == null)
                {
                    sinLeer++;
                }
                else if (string.Equals(emisor, rfc, StringComparison.OrdinalIgnoreCase))
                {
                    emitidas++;
                }
                else
                {
                    recibidas++;
                }
            }

            return new FacturasDelMesEnElSistemaDto
            {
                Mes = m,
                Emitidas = emitidas,
                Recibidas = recibidas,
                SinLeer = sinLeer,
                Canceladas = delMes.Count(d => d.Cancelada),
                UltimaUtc = delMes.Count == 0 ? null : delMes.Max(d => d.CreationTime),
            };
        }).ToList();

        var pedidos = await AsyncExecuter.ToListAsync((await _solicitudes.GetQueryableAsync())
            .Where(s => s.OrganizacionId == organizacionId && s.Tipo == TipoDeSolicitud.DescargaDelSat)
            .OrderByDescending(s => s.CreationTime)
            .Take(20));
        var automaticas = await AsyncExecuter.ToListAsync((await _masivas.GetQueryableAsync())
            .Where(s => s.OrganizacionId == organizacionId)
            .OrderByDescending(s => s.SolicitadaUtc)
            .Take(20));

        return new DescargasDelClienteDto
        {
            Anio = anio,
            TieneCiec = c is { TieneCiec: true },
            RfcDeLaCiec = c is { TieneCiec: true } ? c.CiecRfc : null,
            AutomaticaDisponible = problema == null,
            ProblemaDeLaAutomatica = problema == null ? null : ParaElCliente(problema),
            Aviso = aviso,
            Meses = meses,
            Pedidos = pedidos.Select(s => new PedidoAlDespachoDto
            {
                Id = s.Id,
                Texto = s.Texto,
                Estado = s.Estado.ToString(),
                Respuesta = s.Respuesta,
                CreadoUtc = s.CreationTime,
                AtendidoUtc = s.AtendidaUtc,
            }).ToList(),
            Automaticas = automaticas.Select(s => new SolicitudDeDescargaMasivaDto
            {
                Id = s.Id,
                Anio = s.Anio,
                Mes = s.Mes,
                Emitidas = s.Emitidas,
                Desde = s.Desde,
                Hasta = s.Hasta,
                Automatica = s.Automatica,
                Estado = s.Estado.ToString(),
                Mensaje = s.Mensaje,
                NumeroCfdis = s.NumeroCfdis,
                Paquetes = s.ListaDePaquetes.Count,
                PaquetesBajados = s.PaquetesBajados,
                Nuevas = s.Nuevas,
                Repetidas = s.Repetidas,
                Rechazadas = s.Rechazadas,
                SolicitadaUtc = s.SolicitadaUtc,
                RevisadaUtc = s.RevisadaUtc,
                TerminadaUtc = s.TerminadaUtc,
            }).ToList(),
        };
    }
}
