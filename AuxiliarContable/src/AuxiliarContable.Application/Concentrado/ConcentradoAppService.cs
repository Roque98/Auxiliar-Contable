using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using AuxiliarContable.Autorizacion;
using AuxiliarContable.Contabilidad;
using AuxiliarContable.Documentos;
using AuxiliarContable.MotorFiscal;
using AuxiliarContable.Nomina;
using AuxiliarContable.Organizaciones;
using AuxiliarContable.PerfilesFiscales;
using AuxiliarContable.Sistema;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;

namespace AuxiliarContable.Concentrado;

/// <summary>Ver <see cref="IConcentradoAppService"/>.</summary>
[Authorize]
public class ConcentradoAppService : AuxiliarContableAppService, IConcentradoAppService
{
    private static readonly CultureInfo Mx = CultureInfo.GetCultureInfo("es-MX");

    private readonly IRepository<ImpuestosDelMes, Guid> _impuestos;
    private readonly IRepository<PagoDeObligacion, Guid> _pagos;
    private readonly IRepository<PeriodoDeNomina, Guid> _periodos;
    private readonly IRepository<Trabajador, Guid> _trabajadores;
    private readonly IRepository<PerfilFiscal, Guid> _perfiles;
    private readonly IRepository<Documento, Guid> _documentos;
    private readonly IIdentityUserRepository _usuarios;
    private readonly CalculadoraDeImpuestos _calculadora;
    private readonly Autorizador _autorizador;
    private readonly IMotorFiscal _motor;
    private readonly HojaContable _hoja;

    public ConcentradoAppService(
        IRepository<ImpuestosDelMes, Guid> impuestos,
        IRepository<PagoDeObligacion, Guid> pagos,
        IRepository<PeriodoDeNomina, Guid> periodos,
        IRepository<Trabajador, Guid> trabajadores,
        IRepository<PerfilFiscal, Guid> perfiles,
        IRepository<Documento, Guid> documentos,
        IIdentityUserRepository usuarios,
        CalculadoraDeImpuestos calculadora,
        Autorizador autorizador,
        IMotorFiscal motor,
        HojaContable hoja)
    {
        _hoja = hoja;
        _impuestos = impuestos;
        _pagos = pagos;
        _periodos = periodos;
        _trabajadores = trabajadores;
        _perfiles = perfiles;
        _documentos = documentos;
        _usuarios = usuarios;
        _calculadora = calculadora;
        _autorizador = autorizador;
        _motor = motor;
    }

    // ------------------------------------------------------------------------------------------- deudas fiscales

    public async Task<DeudasFiscalesDto> GetDeudasFiscalesAsync(Guid organizacionId, int anio, int mes)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        Validar(anio, mes);
        var equipo = (await _autorizador.QuienMiraAsync()).Equipo;
        var hoy = Clock.Now.Date;
        var (fila, resultado) = await CalculoAsync(organizacionId, anio, mes);
        var periodo = Periodo(anio, mes);
        var delMes = resultado?.Meses.FirstOrDefault(m => m.Periodo == periodo);
        var pagos = await _pagos.GetListAsync(p => p.OrganizacionId == organizacionId && p.Anio == anio && p.Mes <= mes);
        var perfil = await _perfiles.FirstOrDefaultAsync(p => p.OrganizacionId == organizacionId);
        string? Campo(string clave) => perfil?.Dato(clave)?.Valor?.Trim();
        var obligacionesDelSat = CalculadoraDeImpuestos.Lista(Campo(CamposDelPerfil.Obligaciones));
        bool DiceElSat(params string[] palabras) => obligacionesDelSat.Any(o => palabras.Any(p => Normal(o).Contains(Normal(p))));

        var dto = new DeudasFiscalesDto
        {
            Anio = anio,
            Mes = mes,
            Calculado = resultado != null,
            CalculadoUtc = fila.CalculadoUtc,
            Actualizando = fila.PorActualizar,
            Error = fila.Error,
            PuedeRegistrarPagos = equipo,
            Regimen = resultado?.Regimen.Nombre is { Length: > 0 } n ? $"{resultado.Regimen.Principal} {n}" : resultado?.Regimen.Principal,
            ClaseDelCalculo = resultado?.Detalle?.Clase,
            Fuente = new FuenteDelCalculoDto
            {
                Facturas = fila.Facturas,
                Canceladas = fila.Canceladas,
                Supuestos = resultado?.Supuestos ?? [],
            },
        };
        dto.Avisos.AddRange(resultado?.Avisos ?? []);
        var ultima = (await _documentos.GetQueryableAsync())
            .Where(d => d.OrganizacionId == organizacionId && d.Tipo == TipoDeDocumento.Cfdi)
            .OrderByDescending(d => d.CreationTime).Select(d => (DateTime?)d.CreationTime);
        dto.Fuente.UltimaFacturaUtc = await AsyncExecuter.FirstOrDefaultAsync(ultima);

        var obligaciones = new List<(ObligacionFiscalDto Dto, List<(int Mes, decimal Importe)> PorMes, bool Accesorios)>();

        // ISR propio: el pago provisional del mes (o el definitivo de plataformas / RESICO)
        var isrPorMes = resultado?.Meses.Select(m => (Mes(m.Periodo), m.IsrAPagar ?? 0m)).ToList() ?? [];
        obligaciones.Add((new ObligacionFiscalDto
        {
            Clave = "isr", Nombre = "ISR propio", Nivel = "federal",
            Descripcion = "El impuesto sobre la renta de tu actividad: el pago provisional del mes.",
            Impuesto = delMes?.IsrAPagar, AFavor = delMes?.IsrAFavor ?? 0,
            Renglones = delMes?.RenglonesIsr.ToList() ?? [],
            Fundamento = delMes?.Metodo is { Length: > 0 } metodo
                ? $"Pago provisional, {metodo} LISR. Se presenta a más tardar el día 17 del mes siguiente."
                : "Pagos provisionales del ISR, a más tardar el día 17 del mes siguiente (arts. 14, 106 y 113-E LISR).",
        }, isrPorMes, true));

        // IVA: si el SAT se lo tiene como obligación o mueve IVA
        var ivaPorMes = resultado?.Meses.Select(m => (Mes(m.Periodo), m.IvaAPagar)).ToList() ?? [];
        var mueveIva = resultado?.Meses.Any(m => m.IvaCobrado != 0 || m.IvaPagado != 0) ?? false;
        if (DiceElSat("IVA", "valor agregado") || mueveIva || obligacionesDelSat.Count == 0)
        {
            obligaciones.Add((new ObligacionFiscalDto
            {
                Clave = "iva", Nombre = "IVA", Nivel = "federal",
                Descripcion = "El IVA que cobraste menos el que pagaste y te retuvieron.",
                Impuesto = delMes?.IvaAPagar, AFavor = delMes?.IvaSaldoAFavor ?? 0,
                Renglones = delMes?.RenglonesIva.ToList() ?? [],
                Fundamento = "Pago mensual definitivo, art. 5o-D LIVA: a más tardar el día 17 del mes siguiente.",
            }, ivaPorMes, true));
        }
        else
        {
            dto.NoAplican.Add("IVA: tus obligaciones ante el SAT no lo incluyen y no hay IVA en tus facturas.");
        }

        // IEPS: si el SAT se lo tiene como obligación o hay IEPS en sus facturas
        var iepsPorMes = resultado?.Meses.Where(m => m.IepsAPagar != null).Select(m => (Mes(m.Periodo), m.IepsAPagar ?? 0m)).ToList() ?? [];
        if (DiceElSat("IEPS", "produccion y servicios") || iepsPorMes.Count > 0)
        {
            obligaciones.Add((new ObligacionFiscalDto
            {
                Clave = "ieps", Nombre = "IEPS", Nivel = "federal",
                Descripcion = "Impuesto especial sobre producción y servicios de lo que vendes: el que cobraste menos el que pagaste de la misma clase de bien.",
                Impuesto = delMes?.IepsAPagar ?? (iepsPorMes.Count > 0 || resultado != null ? 0 : null),
                AFavor = delMes?.IepsSaldoAFavor ?? 0,
                Renglones = delMes?.RenglonesIeps.ToList() ?? [],
                Fundamento = "Art. 5o LIEPS: pago mensual a más tardar el día 17 del mes siguiente; se causa al cobrar (art. 10).",
                Nota = iepsPorMes.Count > 0
                    ? "Solo se acredita el IEPS de compras de la misma clase de bien que vendes sin modificarlo (art. 4o LIEPS): aquí se emparejan por tasa o cuota; tu contador revisa que sean de la misma clase."
                    : "No hay IEPS en tus facturas del ejercicio.",
            }, iepsPorMes, true));
        }
        else
        {
            dto.NoAplican.Add("IEPS: no está en tus obligaciones ante el SAT ni en tus facturas.");
        }

        // Retenciones que el cliente hizo a terceros (honorarios, arrendamiento, fletes…) al pagar sus facturas
        var deducciones = resultado?.Detalle?.Deducciones ?? [];
        List<(int, decimal)> RetPorMes(string campo) => Enumerable.Range(1, mes)
            .Select(k => (k, deducciones.Sum(d => d.PorMes.TryGetValue(Periodo(anio, k), out var x) && x.TryGetValue(campo, out var v) ? v : 0m)))
            .ToList();
        var retIsr = RetPorMes("ret_isr");
        var retIva = RetPorMes("ret_iva");
        if (retIsr.Any(r => r.Item2 != 0) || DiceElSat("retenciones de ISR por servicios profesionales", "retenciones por arrendamiento", "retenciones de ISR por arrendamiento"))
        {
            obligaciones.Add((new ObligacionFiscalDto
            {
                Clave = "ret_isr", Nombre = "Retenciones de ISR a terceros", Nivel = "federal",
                Descripcion = "El ISR que retuviste al pagar honorarios, rentas o fletes a personas físicas.",
                Impuesto = retIsr.FirstOrDefault(r => r.Item1 == mes).Item2,
                Renglones =
                [
                    new RenglonDelPapel { Concepto = "ISR retenido en las facturas que pagaste en el mes", Importe = retIsr.FirstOrDefault(r => r.Item1 == mes).Item2,
                        Fundamento = "arts. 106, último párrafo, y 116 LISR", Detalle = "retenciones_a_terceros_isr" },
                ],
                Fundamento = "Arts. 106 y 116 LISR: se entera a más tardar el día 17 del mes siguiente al pago.",
            }, retIsr, true));
        }

        if (retIva.Any(r => r.Item2 != 0) || DiceElSat("retenciones de IVA"))
        {
            obligaciones.Add((new ObligacionFiscalDto
            {
                Clave = "ret_iva", Nombre = "Retenciones de IVA", Nivel = "federal",
                Descripcion = "El IVA que retuviste al pagar servicios a personas físicas, fletes o subcontratación.",
                Impuesto = retIva.FirstOrDefault(r => r.Item1 == mes).Item2,
                Renglones =
                [
                    new RenglonDelPapel { Concepto = "IVA retenido en las facturas que pagaste en el mes", Importe = retIva.FirstOrDefault(r => r.Item1 == mes).Item2,
                        Fundamento = "art. 1o-A LIVA", Detalle = "retenciones_a_terceros_iva" },
                ],
                Fundamento = "Art. 1o-A LIVA: se entera junto con la declaración del mes en que se pagó.",
            }, retIva, true));
        }

        // Nómina: solo si el cliente tiene trabajadores
        var periodos = await _periodos.GetListAsync(p => p.OrganizacionId == organizacionId && p.Fin >= new DateTime(anio, 1, 1)
                                                          && p.Fin < new DateTime(anio, mes, 1).AddMonths(1));
        dto.Fuente.PeriodosDeNomina = periodos.Count;
        var tieneTrabajadores = periodos.Count > 0
                                || await _trabajadores.AnyAsync(t => t.OrganizacionId == organizacionId && t.FechaBaja == null)
                                || Normal(Campo(CamposDelPerfil.TieneTrabajadores) ?? "") is "si" or "true"
                                || DiceElSat("sueldos y salarios", "salarios");
        var dias = new Dictionary<string, int>();
        var recargosEstatales = new Dictionary<string, IsnPorEstado.Regla>();
        // Lo que el despacho aceptó de las leyes que subió el cliente: manda sobre las tablas del sistema solo para él.
        var ajustes = await LazyServiceProvider.LazyGetRequiredService<LeyesDelCliente.AjustesDeLeyes>().DeAsync(organizacionId);
        dto.ObligacionesLocales = [.. ajustes.Obligaciones.Select(o => new ObligacionLocalDto
        {
            Titulo = o.Titulo, Valor = o.Valor, Condicion = o.Condicion, Periodicidad = o.Periodicidad, FechaLimite = o.FechaLimite,
            Fundamento = o.Fundamento, Tipo = o.Tipo,
        })];
        if (tieneTrabajadores)
        {
            var regla = await NominaAsync(obligaciones, periodos, anio, mes, dto, Campo(CamposDelPerfil.DomicilioFiscal), ajustes);
            if (regla?.Dia is { } dia)
            {
                dias["isn"] = dia;
            }

            if (regla?.Tasa != null)
            {
                recargosEstatales["isn"] = regla;
            }
        }
        else
        {
            dto.NoAplican.Add("Nómina (retenciones de ISR por salarios, cuotas al IMSS, INFONAVIT e impuesto sobre nómina): no tienes trabajadores registrados.");
        }

        // Lo pagado, los atrasos y sus accesorios
        var adeudos = new List<(ObligacionFiscalDto Dto, AdeudoAnteriorDto Adeudo)>();
        foreach (var (o, porMes, conAccesorios) in obligaciones)
        {
            o.Periodo = o.Periodo is { Length: > 0 } ? o.Periodo : NombreDelMes(anio, mes);
            var diaLimite = dias.GetValueOrDefault(o.Clave, 17);
            o.Limite ??= Limite(anio, mes, diaLimite);
            o.Pagos = pagos.Where(p => p.Clave == o.Clave && p.Mes == mes).Select(ADto).ToList();
            o.Pagado = o.Pagos.Sum(p => p.Importe);
            foreach (var (k, importe) in porMes.Where(x => x.Mes < mes))
            {
                var pagado = pagos.Where(p => p.Clave == o.Clave && p.Mes == k).Sum(p => p.Importe);
                var saldo = Math.Round(importe - pagado, 2);
                if (saldo <= 0.5m)
                {
                    continue;
                }

                var a = new AdeudoAnteriorDto
                {
                    Mes = k, Periodo = NombreDelMes(anio, k), Impuesto = importe, Pagado = pagado, Limite = Limite(anio, k, diaLimite), Total = saldo,
                };
                o.Adeudos.Add(a);
                if (conAccesorios && a.Limite < hoy)
                {
                    adeudos.Add((o, a));
                }
                else if (a.Limite < hoy && recargosEstatales.TryGetValue(o.Clave, out var r))
                {
                    // Contribución estatal: recargos a la tasa mensual de la ley del estado, por mes o fracción.
                    a.MesesDeAtraso = MesesDeMora(a.Limite, hoy);
                    a.Factor = 1;
                    a.Recargos = Math.Round(saldo * r.Tasa!.Value * a.MesesDeAtraso, 2);
                    a.Total = Math.Round(saldo + a.Recargos, 2);
                    a.Fundamento = $"Recargos al {r.Tasa.Value * 100:0.##} % mensual ({r.FundamentoRecargos}); sin actualización.";
                }
            }
        }

        await AccesoriosAsync(adeudos, hoy, dto);
        foreach (var (o, _, _) in obligaciones)
        {
            Cerrar(o, hoy);
            dto.Obligaciones.Add(o);
        }

        dto.TotalAPagar = dto.Obligaciones.Sum(o => o.Total);
        return dto;
    }

    /// <summary>Las obligaciones de nómina; devuelve la regla del ISN del estado (plazo y recargos), si se conoce.</summary>
    private async Task<IsnPorEstado.Regla?> NominaAsync(List<(ObligacionFiscalDto, List<(int Mes, decimal Importe)>, bool)> obligaciones,
        List<PeriodoDeNomina> periodos, int anio, int mes, DeudasFiscalesDto dto, string? domicilio, LeyesDelCliente.AjustesDeLeyes.Ajustes ajustes)
    {
        var calculados = periodos.Where(p => p.Resultado != null)
            .Select(p => (p.Fin.Month, Nomina: JsonSerializer.Deserialize<NominaDelMotor>(p.Resultado!)!)).ToList();
        var sinCalcular = periodos.Count(p => p.Resultado == null && p.Fin.Month == mes);
        if (sinCalcular > 0)
        {
            dto.Avisos.Add($"{sinCalcular} periodo(s) de nómina del mes sin calcular: no están en las cifras de nómina.");
        }

        var delMes = calculados.Where(c => c.Month == mes).Select(c => c.Nomina).ToList();
        List<(int, decimal)> PorMes(Func<NominaDelMotor, decimal> f) =>
            Enumerable.Range(1, mes).Select(k => (k, calculados.Where(c => c.Month == k).Sum(c => f(c.Nomina)))).ToList();

        var isr = PorMes(n => n.Totales.IsrRetenido);
        obligaciones.Add((new ObligacionFiscalDto
        {
            Clave = "ret_isr_salarios", Nombre = "Retenciones de ISR por salarios", Nivel = "federal",
            Descripcion = "El ISR que retuviste a tus trabajadores en sus recibos de nómina.",
            Impuesto = delMes.Count > 0 ? delMes.Sum(n => n.Totales.IsrRetenido) : null,
            Renglones =
            [
                new RenglonDelPapel { Concepto = $"ISR de la tarifa en {delMes.Count} periodo(s) de nómina", Importe = delMes.Sum(n => n.Totales.Isr), Fundamento = "art. 96 LISR" },
                new RenglonDelPapel { Concepto = "(−) Subsidio para el empleo", Importe = delMes.Sum(n => n.Totales.Subsidio), Fundamento = "Decreto de subsidio para el empleo" },
                new RenglonDelPapel { Concepto = "(=) ISR retenido a enterar", Importe = delMes.Sum(n => n.Totales.IsrRetenido), Tipo = "resultado" },
            ],
            Fundamento = "Art. 96 LISR: las retenciones se enteran a más tardar el día 17 del mes siguiente.",
            Nota = delMes.Count == 0 ? "No hay nómina calculada del mes." : null,
        }, isr, true));

        // IMSS (mensual) e INFONAVIT con retiro, cesantía y vejez (bimestral): las cuotas las suma el motor
        async Task<CuotasDeNomina?> CuotasAsync(List<NominaDelMotor> calculos)
        {
            if (calculos.Count == 0)
            {
                return null;
            }

            try
            {
                return await _motor.CuotasDeNominaAsync(calculos);
            }
            catch (MotorFiscalNoDisponibleException ex)
            {
                Logger.LogWarning(ex, "El motor no pudo sumar las cuotas del concentrado");
                if (!dto.Avisos.Any(a => a.Contains("IMSS")))
                {
                    dto.Avisos.Add("El motor fiscal no respondió: las cuotas al IMSS e INFONAVIT no se pudieron sumar ahora.");
                }

                return null;
            }
        }

        var bimestral = mes % 2 == 0;
        var cuotas = await CuotasAsync(delMes);
        // Los meses anteriores también: si no se pagaron, llevan actualización y recargos como el CFF (art. 40-A LSS).
        var imssPorMes = new List<(int Mes, decimal Importe)>();
        foreach (var k in calculados.Select(c => c.Month).Where(k => k < mes).Distinct().Order())
        {
            var c = await CuotasAsync(calculados.Where(x => x.Month == k).Select(x => x.Nomina).ToList());
            if (c != null)
            {
                imssPorMes.Add((k, c.TotalMensual));
            }
        }

        var cuotasDelBimestre = bimestral
            ? await CuotasAsync(calculados.Where(c => c.Month == mes || c.Month == mes - 1).Select(c => c.Nomina).ToList())
            : null;
        obligaciones.Add((new ObligacionFiscalDto
        {
            Clave = "imss", Nombre = "Cuotas obrero-patronales al IMSS", Nivel = "federal",
            Descripcion = "Las cuotas mensuales del seguro social de tus trabajadores (la parte del patrón y la que les retuviste).",
            Impuesto = cuotas?.TotalMensual,
            Renglones = cuotas == null ? [] : cuotas.Mensuales.Select(c => new RenglonDelPapel
            {
                Concepto = $"{c.Ramo} (patrón {c.Patron.ToString("C", Mx)}, trabajador {c.Obrero.ToString("C", Mx)})", Importe = c.Total, Fundamento = "LSS",
            }).Append(new RenglonDelPapel { Concepto = "(=) Cuotas del mes", Importe = cuotas.TotalMensual, Tipo = "resultado" }).ToList(),
            Fundamento = "Arts. 39 y 39-A LSS: las cuotas mensuales se pagan a más tardar el día 17 del mes siguiente; si no, llevan actualización y recargos en los términos del CFF (art. 40-A LSS).",
            Nota = "Los meses anteriores salen de la nómina calculada en la plataforma: si pagaste con el SUA, registra el pago para que no aparezcan como adeudo.",
        }, imssPorMes, true));

        var bimestre = (mes + 1) / 2;
        obligaciones.Add((new ObligacionFiscalDto
        {
            Clave = "infonavit", Nombre = "INFONAVIT y retiro (bimestral)", Nivel = "federal",
            Descripcion = "Aportaciones a la vivienda y al retiro, cesantía y vejez de tus trabajadores: se pagan cada dos meses.",
            Periodo = $"{bimestre}.º bimestre de {anio}",
            Impuesto = cuotasDelBimestre?.TotalBimestral,
            Renglones = cuotasDelBimestre == null ? [] : cuotasDelBimestre.Bimestrales
                .Select(c => new RenglonDelPapel { Concepto = c.Ramo, Importe = c.Total, Fundamento = "LINFONAVIT / LSS" })
                .Append(new RenglonDelPapel { Concepto = "(=) Aportaciones del bimestre", Importe = cuotasDelBimestre.TotalBimestral, Tipo = "resultado" }).ToList(),
            Fundamento = "Art. 29-II LINFONAVIT y art. 39 LSS: a más tardar el día 17 del mes siguiente al bimestre.",
            Nota = bimestral ? null : $"El bimestre termina en {NombreDelMes(anio, mes + 1)}: se paga con ese mes.",
        }, [], false));

        // La tasa del ISN aceptada de la ley del cliente se aplica también a lo ya calculado (sin volver a llamar al motor).
        var tasaPropia = ajustes.IsnTasa?.Numero;
        decimal IsnDe(NominaDelMotor n) => tasaPropia is { } t ? Math.Round(n.Totales.TotalPercepciones * t, 2) : n.Isn.Importe;
        var isn = PorMes(IsnDe);
        var muestra = delMes.Select(n => n.Isn).FirstOrDefault(i => i.Estado != null)
                      ?? calculados.Select(c => c.Nomina.Isn).LastOrDefault(i => i.Estado != null);
        if (tasaPropia is { } tp && muestra != null && muestra.Tasa != tp)
        {
            dto.Avisos.Add($"El impuesto sobre nómina va al {tp * 100:0.####} % según la ley que subió el cliente (el sistema tenía {muestra.Tasa * 100:0.####} %).");
            muestra = new IsnDeNomina { Estado = muestra.Estado, Tasa = tp, Importe = muestra.Importe, Fundamento = ajustes.IsnTasa!.Fundamento };
        }

        var regla = IsnPorEstado.Buscar(muestra?.Estado, anio) ?? IsnPorEstado.Buscar(domicilio, anio);
        if (ajustes.IsnDia is { } diaPropio)
        {
            regla = (regla ?? new IsnPorEstado.Regla(diaPropio.Estado ?? "", diaPropio.Estado ?? "", null, "", null, ""))
                with { Dia = (int)diaPropio.Numero, FundamentoPlazo = diaPropio.Fundamento, HeredadoDe = null };
        }

        if (ajustes.RecargosTasa is { } recargosPropios)
        {
            regla = (regla ?? new IsnPorEstado.Regla(recargosPropios.Estado ?? "", recargosPropios.Estado ?? "", null, "", null, ""))
                with { Tasa = recargosPropios.Numero, FundamentoRecargos = recargosPropios.Fundamento };
        }

        if (regla?.HeredadoDe is { } heredado)
        {
            dto.Avisos.Add($"Las leyes estatales de {anio} aún no están cargadas en el sistema: la fecha límite del impuesto sobre nómina "
                           + $"es la de {heredado} y sus recargos no se calculan hasta cargar la tasa de {anio}.");
        }

        obligaciones.Add((new ObligacionFiscalDto
        {
            Clave = "isn", Nombre = "Impuesto sobre nómina", Nivel = "estatal",
            Descripcion = $"El impuesto de tu estado{(muestra?.Estado is { } e ? $" ({e})" : "")} sobre lo que pagas a tus trabajadores.",
            Impuesto = delMes.Count > 0 ? delMes.Sum(IsnDe) : null,
            LimiteAproximado = regla?.Dia == null,
            Renglones = muestra == null ? [] :
            [
                new RenglonDelPapel { Concepto = "Tasa del estado", Importe = muestra.Tasa * 100, Tipo = "tasa", Fundamento = muestra.Fundamento },
                new RenglonDelPapel { Concepto = "(=) Impuesto sobre nómina del mes", Importe = delMes.Sum(IsnDe), Tipo = "resultado" },
            ],
            Fundamento = muestra?.Fundamento is { Length: > 0 } f ? f : "Ley de hacienda de tu estado.",
            Nota = (regla?.Dia != null
                       ? $"Fecha límite: día {regla.Dia} del mes siguiente ({regla.FundamentoPlazo}"
                         + (regla.HeredadoDe is { } h ? $", ley vigente en {h}" : "") + "). "
                       : "La fecha límite la fija la ley de tu estado; se muestra el día 17 del mes siguiente, que es el usual. ")
                   + (regla?.Tasa != null
                       ? $"Si se paga tarde: recargos del {regla.Tasa.Value * 100:0.##} % mensual ({regla.FundamentoRecargos})."
                       : regla?.HeredadoDe != null
                           ? $"Los recargos de tu estado no se calculan aquí: la tasa de {anio} sale de su ley de ingresos {anio}, que aún no está cargada."
                           : "Los recargos de tu estado no se calculan aquí: su tasa no está en las leyes que tiene el sistema."),
        }, isn, false));
        return regla;
    }

    private async Task AccesoriosAsync(List<(ObligacionFiscalDto Dto, AdeudoAnteriorDto Adeudo)> adeudos, DateTime hoy, DeudasFiscalesDto dto)
    {
        if (adeudos.Count == 0)
        {
            return;
        }

        try
        {
            var r = await _motor.AccesoriosAsync(
                adeudos.Select((a, i) => new AdeudoParaElMotor($"{i}", a.Adeudo.Total, a.Adeudo.Limite)).ToList(), hoy);
            foreach (var x in r.Adeudos)
            {
                if (!int.TryParse(x.Clave, out var i) || i < 0 || i >= adeudos.Count)
                {
                    continue;
                }

                var a = adeudos[i].Adeudo;
                a.MesesDeAtraso = x.Meses;
                a.Factor = x.Factor;
                a.Actualizacion = x.Actualizacion;
                a.Recargos = x.Recargos;
                a.Total = x.Total;
                a.Fundamento = x.Fundamento;
                if (x.Aviso is { Length: > 0 } aviso && !dto.Avisos.Contains(aviso))
                {
                    dto.Avisos.Add(aviso);
                }
            }
        }
        catch (MotorFiscalNoDisponibleException ex)
        {
            Logger.LogWarning(ex, "El motor no pudo calcular los accesorios");
            dto.Avisos.Add("El motor fiscal no respondió: los meses atrasados se muestran sin actualización ni recargos.");
        }
    }

    /// <summary>Suma lo atrasado al cálculo de la obligación y decide su estado.</summary>
    private static void Cerrar(ObligacionFiscalDto o, DateTime hoy)
    {
        o.Actualizacion = o.Adeudos.Sum(a => a.Actualizacion);
        o.Recargos = o.Adeudos.Sum(a => a.Recargos);
        var delPeriodo = Math.Max(0, (o.Impuesto ?? 0) - o.Pagado);
        o.Total = Math.Round(delPeriodo + o.Adeudos.Sum(a => a.Total), 2);
        if (o.Adeudos.Count > 0)
        {
            o.Renglones.Add(new RenglonDelPapel { Concepto = "Lo que falta pagar de meses anteriores", Tipo = "nota" });
            foreach (var a in o.Adeudos)
            {
                o.Renglones.Add(new RenglonDelPapel
                {
                    Concepto = $"(+) {Primera(a.Periodo)}: sin pagar", Importe = a.Impuesto - a.Pagado,
                    Fundamento = $"debió pagarse el {a.Limite:dd/MM/yyyy}",
                });
                if (a.Actualizacion != 0)
                {
                    o.Renglones.Add(new RenglonDelPapel
                    {
                        Concepto = $"(+) Actualización de {a.Periodo} (factor {a.Factor:0.0000})", Importe = a.Actualizacion, Fundamento = "art. 17-A CFF",
                    });
                }

                if (a.Recargos != 0)
                {
                    o.Renglones.Add(new RenglonDelPapel
                    {
                        Concepto = $"(+) Recargos de {a.Periodo} ({a.MesesDeAtraso} mes(es))", Importe = a.Recargos, Fundamento = "art. 21 CFF",
                    });
                }
            }
        }

        if (o.Pagado > 0)
        {
            o.Renglones.Add(new RenglonDelPapel { Concepto = "(−) Ya pagado de este periodo", Importe = o.Pagado });
        }

        if (o.Adeudos.Count > 0 || o.Pagado > 0)
        {
            o.Renglones.Add(new RenglonDelPapel { Concepto = "(=) Total a pagar hoy", Importe = o.Total, Tipo = "resultado" });
        }

        o.Estado = o.Impuesto == null && o.Adeudos.Count == 0 ? (o.Nota != null && o.Clave == "infonavit" ? "en_curso" : "sin_calcular")
            : o.Total > 0.5m ? (o.Adeudos.Any(a => a.Limite < hoy) || (o.Limite < hoy && delPeriodo > 0.5m) ? "vencido" : "por_pagar")
            : o.AFavor > 0.5m ? "a_favor"
            : o.Pagado > 0 ? "pagado"
            : "sin_impuesto";
    }

    // ------------------------------------------------------------------------------------------- detalle

    public async Task<PapelDelAnioDto> GetPapelDelAnioAsync(Guid organizacionId, int anio, int mes)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        Validar(anio, mes);
        var (fila, resultado) = await CalculoAsync(organizacionId, anio, mes);
        var dto = new PapelDelAnioDto
        {
            Anio = anio, Mes = mes, Calculado = resultado != null, Actualizando = fila.PorActualizar,
            Regimen = resultado?.Regimen.Nombre is { Length: > 0 } n ? $"{resultado.Regimen.Principal} {n}" : resultado?.Regimen.Principal,
        };
        if (resultado == null)
        {
            return dto;
        }

        dto.Impuestos.AddRange(PapelDelAnio(resultado.Meses, anio, mes));
        return dto;
    }

    public async Task<IvaPorTasaDelMesDto> GetIvaPorTasaAsync(Guid organizacionId, int anio, int mes)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        Validar(anio, mes);
        var (_, resultado) = await CalculoAsync(organizacionId, anio, mes);
        var dto = new IvaPorTasaDelMesDto { Anio = anio, Mes = mes, Calculado = resultado?.Detalle != null };
        var d = resultado?.Detalle;
        if (d == null)
        {
            return dto;
        }

        var periodo = Periodo(anio, mes);
        static decimal? BaseDelMes(FacturaDelCalculo f, string periodo) =>
            f.PorMes.TryGetValue(periodo, out var x) ? (x.TryGetValue("base", out var b) ? b : x.TryGetValue("deducible", out var de) ? de : null) : null;
        var cobradas = d.Ingresos.Select(f => (f, b: BaseDelMes(f, periodo))).Where(x => x.b is { } v && v != 0).ToList();
        var pagadas = d.Deducciones.Where(f => f.Tipo != "Nómina").Select(f => (f, b: BaseDelMes(f, periodo))).Where(x => x.b is { } v && v != 0).ToList();

        var uuids = cobradas.Concat(pagadas).Select(x => x.f.Uuid.ToUpperInvariant()).Where(u => u.Length > 0).Distinct().ToList();
        var huellas = new Dictionary<string, HuellaFiscal>(StringComparer.OrdinalIgnoreCase);
        if (uuids.Count > 0)
        {
            var almacen = LazyServiceProvider.LazyGetRequiredService<AlmacenDeDocumentos>();
            var docs = await AsyncExecuter.ToListAsync((await _documentos.GetQueryableAsync())
                .Where(x => x.OrganizacionId == organizacionId && x.Tipo == TipoDeDocumento.Cfdi && x.Uuid != null && uuids.Contains(x.Uuid)));
            foreach (var doc in docs)
            {
                if (huellas.ContainsKey(doc.Uuid!))
                {
                    continue;
                }

                try
                {
                    if (HuellaFiscal.Leer(await almacen.LeerAsync(doc)) is { } h)
                    {
                        huellas[doc.Uuid!] = h;
                    }
                }
                catch (AbpException)
                {
                    // Sin XML legible: cae en «sin XML».
                }
            }
        }

        HuellaFiscal? De(FacturaDelCalculo f) => huellas.TryGetValue(f.Uuid, out var h) ? h : null;
        dto.Cobrado = PorTasa(cobradas.Select(x => (x.b!.Value, De(x.f))));
        dto.Pagado = PorTasa(pagadas.Select(x => (x.b!.Value, De(x.f))));
        (dto.Proporcion, dto.Explicacion) = Proporcion(dto.Cobrado);
        return dto;
    }

    private static readonly string[] OrdenDeTasas = ["16", "8", "7", "0", "exento", "no_objeto", "sin_xml"];

    /// <summary>
    /// Reparte la base de cada factura en el mes (lo cobrado o pagado, sin IVA) entre sus tasas, en la misma proporción que
    /// trae su XML. Una factura cobrada a medias aporta a cada tasa la parte que le toca.
    /// </summary>
    public static List<RenglonPorTasaDto> PorTasa(IEnumerable<(decimal BaseDelMes, HuellaFiscal? Huella)> facturas)
    {
        var r = new Dictionary<string, RenglonPorTasaDto>();
        void Sumar(string tasa, decimal b, decimal iva)
        {
            if (!r.TryGetValue(tasa, out var x))
            {
                x = new RenglonPorTasaDto { Tasa = tasa, Titulo = TituloDeTasa(tasa) };
                r[tasa] = x;
            }

            x.Base += b;
            x.Iva += iva;
            x.Facturas++;
        }

        foreach (var (baseDelMes, h) in facturas)
        {
            var total = h == null ? 0 : h.IvaPorTasa.Values.Sum(v => v.Base) + h.BaseExenta + h.BaseNoObjeto;
            if (h == null || total == 0)
            {
                Sumar("sin_xml", baseDelMes, 0);
                continue;
            }

            var factor = baseDelMes / total;
            foreach (var (tasa, v) in h.IvaPorTasa)
            {
                Sumar(tasa, Math.Round(v.Base * factor, 2), Math.Round(v.Iva * factor, 2));
            }

            if (h.BaseExenta != 0)
            {
                Sumar("exento", Math.Round(h.BaseExenta * factor, 2), 0);
            }

            if (h.BaseNoObjeto != 0)
            {
                Sumar("no_objeto", Math.Round(h.BaseNoObjeto * factor, 2), 0);
            }
        }

        return r.Values.OrderBy(x => Array.IndexOf(OrdenDeTasas, x.Tasa) is var i && i < 0 ? 99 : i).ToList();
    }

    /// <summary>Art. 5o, fracc. V, inciso d) LIVA: valor de los actos gravados (incluida la tasa 0) entre el total de actos
    /// gravados y exentos del mes. Lo no objeto no entra.</summary>
    public static (decimal? Proporcion, string Explicacion) Proporcion(List<RenglonPorTasaDto> cobrado)
    {
        var gravados = cobrado.Where(x => x.Tasa is "16" or "8" or "7" or "0").Sum(x => x.Base);
        var exentos = cobrado.Where(x => x.Tasa == "exento").Sum(x => x.Base);
        if (gravados + exentos == 0)
        {
            return (null, "Sin actos gravados ni exentos cobrados en el mes.");
        }

        var p = Math.Round(gravados / (gravados + exentos) * 100m, 4);
        return (p, exentos == 0
            ? "Todos los actos cobrados están gravados: el IVA de los gastos que se usan para ambos se acredita completo."
            : "Hay actos exentos: el IVA de los gastos que se usan indistintamente para gravados y exentos se acredita en esta proporción (art. 5o, fracc. V, inciso d) LIVA).");
    }

    private static string TituloDeTasa(string tasa) => tasa switch
    {
        "16" => "Gravado al 16 %",
        "8" => "Gravado al 8 % (frontera)",
        "7" => "Gravado al 7 %",
        "0" => "Tasa 0 %",
        "exento" => "Exento",
        "no_objeto" => "No objeto de IVA",
        "sin_xml" => "Sin XML para desglosar",
        _ => $"Tasa {tasa} %",
    };

    /// <summary>
    /// Junta los renglones de cada mes en una tabla: un renglón por concepto (en el orden en que aparecen) y una columna
    /// por mes. El ISR de los arts. 14 y 106 es provisional y acumula desde enero; el de RESICO (113-E), plataformas
    /// (113-A) y el IVA y el IEPS son mensuales definitivos.
    /// </summary>
    public static List<PapelDeImpuestoDto> PapelDelAnio(IReadOnlyList<MesDeImpuestos> meses, int anio, int mes)
    {
        var delMes = meses.FirstOrDefault(m => m.Periodo == Periodo(anio, mes));
        var metodo = delMes?.Metodo ?? meses.LastOrDefault(m => m.Metodo != null)?.Metodo ?? "";
        var isrDefinitivo = metodo.Contains("113-E") || metodo.Contains("113-A");
        var r = new List<PapelDeImpuestoDto>
        {
            Papel("isr", "ISR propio", !isrDefinitivo, isrDefinitivo
                ? "Pago mensual (" + metodo + " LISR): cada mes se calcula solo con lo de ese mes."
                : "Pago provisional acumulado desde enero" + (metodo.Length > 0 ? " (" + metodo + " LISR)" : "") + ": por eso se ven todos los meses.",
                meses, anio, mes, m => m.RenglonesIsr),
            Papel("iva", "IVA", false, "Pago mensual definitivo (art. 5o-D LIVA): cada mes con lo de ese mes.", meses, anio, mes, m => m.RenglonesIva),
        };
        if (meses.Any(m => m.RenglonesIeps.Count > 0))
        {
            r.Add(Papel("ieps", "IEPS", false, "Pago mensual definitivo (art. 5o LIEPS).", meses, anio, mes, m => m.RenglonesIeps));
        }

        return r;
    }

    private static PapelDeImpuestoDto Papel(string clave, string nombre, bool acumulativo, string explicacion,
        IReadOnlyList<MesDeImpuestos> meses, int anio, int mes, Func<MesDeImpuestos, List<RenglonDelPapel>> renglones)
    {
        var papel = new PapelDeImpuestoDto { Clave = clave, Nombre = nombre, Acumulativo = acumulativo, Explicacion = explicacion };
        var porConcepto = new Dictionary<string, FilaDelPapelDto>();
        for (var k = 1; k <= mes; k++)
        {
            var m = meses.FirstOrDefault(x => x.Periodo == Periodo(anio, k));
            if (m == null)
            {
                continue;
            }

            foreach (var x in renglones(m))
            {
                if (!porConcepto.TryGetValue(x.Concepto, out var f))
                {
                    f = new FilaDelPapelDto
                    {
                        Concepto = x.Concepto, Fundamento = x.Fundamento, Tipo = x.Tipo, Detalle = x.Detalle,
                        Importes = Enumerable.Repeat<decimal?>(null, mes).ToList(),
                    };
                    porConcepto[x.Concepto] = f;
                    papel.Filas.Add(f);
                }

                f.Importes[k - 1] = x.Importe;
            }
        }

        return papel;
    }

    public async Task<DetalleDeRenglonDto> GetDetalleAsync(Guid organizacionId, int anio, int mes, string detalle, bool soloDelMes)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        Validar(anio, mes);
        var (_, resultado) = await CalculoAsync(organizacionId, anio, mes);
        var d = resultado?.Detalle ?? throw new UserFriendlyException("El cálculo de este mes todavía no está listo; intenta en un momento.");
        var periodo = Periodo(anio, mes);
        decimal DelMes(FacturaDelCalculo f, string campo) => f.PorMes.TryGetValue(periodo, out var x) && x.TryGetValue(campo, out var v) ? v : 0;
        decimal Hasta(FacturaDelCalculo f, string campo) =>
            f.PorMes.Where(p => string.CompareOrdinal(p.Key, periodo) <= 0).Sum(p => p.Value.TryGetValue(campo, out var v) ? v : 0);
        decimal Aporta(FacturaDelCalculo f, string campo) => soloDelMes ? DelMes(f, campo) : Hasta(f, campo);
        bool EsDelPeriodo(FacturaDelCalculo f) => soloDelMes ? f.Fecha.StartsWith(periodo, StringComparison.Ordinal) : true;
        var dto = new DetalleDeRenglonDto { Detalle = detalle, SoloDelMes = soloDelMes };
        var alcance = soloDelMes ? $"de {NombreDelMes(anio, mes)}" : $"de enero a {NombreDelMes(anio, mes)}";

        switch (detalle)
        {
            case "ingresos":
            case "iva_cobrado":
            case "retenciones_isr":
            case "retenciones_iva":
            {
                var campo = detalle switch { "iva_cobrado" => "iva", "retenciones_isr" => "ret_isr", "retenciones_iva" => "ret_iva", _ => "base" };
                var nominal = d.Clase == "pm" && detalle == "ingresos";
                dto.Titulo = detalle switch
                {
                    "iva_cobrado" => $"IVA cobrado {alcance}",
                    "retenciones_isr" => $"ISR que te retuvieron tus clientes {alcance}",
                    "retenciones_iva" => $"IVA que te retuvieron tus clientes {alcance}",
                    _ => nominal ? $"Ingresos facturados {alcance}" : $"Ingresos cobrados {alcance}",
                };
                dto.Explicacion = nominal
                    ? "Como persona moral, en los pagos provisionales cuentan los ingresos facturados aunque no estén cobrados (art. 14 LISR)."
                    : "Cuentan cuando se cobran: las facturas de contado (PUE) en su fecha y las de crédito (PPD) cuando llega su complemento de pago o el banco muestra el cobro (arts. 102 LISR y 1o-B LIVA).";
                var cuentan = d.Ingresos.Where(f => Aporta(f, campo) != 0).ToList();
                dto.Grupos.Add(Grupo("consideradas", nominal ? "Facturadas" : "Cobradas (sí cuentan)", "", cuentan, f => Aporta(f, campo),
                    campo == "iva" ? PorTasa : f => ComoSeCobro(f, nominal)));
                if (!nominal && campo is "base" or "iva")
                {
                    var porCobrar = d.Ingresos.Where(f => f.Estado is "por_cobrar" or "cobro_parcial" && EsDelPeriodo(f) && Aporta(f, campo) == 0).ToList();
                    dto.Grupos.Add(Grupo("por_definir", "Por cobrar (todavía no cuentan)",
                        "Facturas a crédito (PPD) sin cobro: se acumulan cuando las cobres.", porCobrar, f => campo == "iva" ? f.Iva : f.Base));
                    var noCuentan = d.Ingresos.Where(f => f.Estado == "no_cuenta" && EsDelPeriodo(f)).ToList();
                    dto.Grupos.Add(Grupo("no_consideradas", "No cuentan", "Notas de crédito que aplican un anticipo o rebajan una factura PPD: su complemento ya paga el saldo neto.",
                        noCuentan, f => f.Base));
                }

                break;
            }

            case "deducciones":
            case "iva_acreditable":
            case "retenciones_a_terceros_isr":
            case "retenciones_a_terceros_iva":
            {
                var campo = detalle switch { "iva_acreditable" => "iva_acreditable", "retenciones_a_terceros_isr" => "ret_isr", "retenciones_a_terceros_iva" => "ret_iva", _ => "deducible" };
                dto.Titulo = detalle switch
                {
                    "iva_acreditable" => $"IVA acreditable {alcance}",
                    "retenciones_a_terceros_isr" => $"ISR que retuviste {alcance}",
                    "retenciones_a_terceros_iva" => $"IVA que retuviste {alcance}",
                    _ => $"Deducciones autorizadas {alcance}",
                };
                dto.Explicacion = d.Clase switch
                {
                    "pm" when detalle == "deducciones" => "Como persona moral, tus pagos provisionales no restan deducciones (se paga sobre ingresos × coeficiente, art. 14 LISR): las deducciones cuentan en la declaración anual. La lista te sirve para revisarlas.",
                    "resico_pf" when detalle == "deducciones" => "En RESICO no hay deducciones para el ISR (art. 113-E LISR); la lista sirve para tu IVA acreditable.",
                    "arrendamiento" when detalle == "deducciones" => "Con la deducción opcional del 35 % (art. 115 LISR) las facturas no restan para el ISR; sí cuentan para el IVA acreditable.",
                    _ => "Cuentan cuando se pagan y si la factura cumple los requisitos para tu régimen (arts. 27 y 28 LISR para personas morales; 103, 105 y 147 para personas físicas). El IVA de lo no deducible tampoco se acredita (art. 5o-I LIVA).",
                };
                var si = d.Deducciones.Where(f => Aporta(f, campo) != 0).ToList();
                dto.Grupos.Add(Grupo("consideradas", campo is "deducible" or "iva_acreditable" ? "Autorizadas" : "Consideradas", "", si, f => Aporta(f, campo),
                    campo is "deducible" or "iva_acreditable" ? TipoDeGasto : null));
                if (campo is "deducible" or "iva_acreditable")
                {
                    var no = d.Deducciones.Where(f => (f.Estado == "no_considerada" || f.Estado == "parcial") && (EsDelPeriodo(f) || f.Meses.Contains(periodo))).ToList();
                    dto.Grupos.Add(Grupo("no_consideradas", "No autorizadas",
                        "No se tomaron (o solo en parte), separadas por el motivo: toca una para ver el porqué y, si se puede, cómo corregirlo.", no,
                        f => campo == "iva_acreditable" ? f.Iva - Aporta(f, campo) : f.Base - Aporta(f, campo), PorQueNo));
                    var pendientes = d.Deducciones.Where(f => f.Estado is "por_definir" or "pago_parcial" && EsDelPeriodo(f) && Aporta(f, campo) == 0).ToList();
                    dto.Grupos.Add(Grupo("por_definir", "Pendientes por definir",
                        "Todavía no cuentan: falta el pago, su complemento o una respuesta tuya.", pendientes, f => campo == "iva_acreditable" ? f.Iva : f.Base,
                        QueFalta));
                }

                break;
            }

            default:
                throw new UserFriendlyException("Ese renglón no tiene detalle.");
        }

        return dto;
    }

    public async Task<PapelDelMesDto> GetPapelDelMesAsync(Guid organizacionId, int anio, int mes)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        Validar(anio, mes);
        var (_, resultado) = await CalculoAsync(organizacionId, anio, mes);
        var dto = new PapelDelMesDto { Anio = anio, Mes = mes, Calculado = resultado?.Detalle != null };
        if (resultado?.Detalle is not { } d)
        {
            return dto;
        }

        PapelDelMes(dto, d, anio, mes);
        return dto;
    }

    /// <summary>
    /// Arma el papel del mes. Ingresos: lo facturado en el mes, sus notas de crédito, la cobranza (de las facturas del mes y
    /// de meses anteriores), lo no cobrado y lo que no cuenta; al final lo que entra al cálculo. Egresos: lo recibido en
    /// el mes, lo deducible, lo no deducible y lo pendiente. Las facturas se cuentan por su fecha; los cobros y pagos, por el mes.
    /// </summary>
    public static void PapelDelMes(PapelDelMesDto dto, DetalleDelCalculo d, int anio, int mes)
    {
        var periodo = Periodo(anio, mes);
        decimal DelMes(FacturaDelCalculo f, string campo) => f.PorMes.TryGetValue(periodo, out var x) && x.TryGetValue(campo, out var v) ? v : 0;
        bool Fechada(FacturaDelCalculo f) => f.Fecha.StartsWith(periodo, StringComparison.Ordinal);
        bool Nota(FacturaDelCalculo f) => f.Estado == "nota_de_credito" || f.Tipo.StartsWith("Egreso", StringComparison.OrdinalIgnoreCase);
        var nominal = d.Clase == "pm";
        dto.Explicacion = nominal
            ? "Persona moral: para el pago provisional cuentan los ingresos facturados aunque no se cobren (art. 14 LISR); la cobranza es informativa."
            : "Los ingresos cuentan cuando se cobran y los gastos cuando se pagan (arts. 102 y 105 LISR, 1o-B LIVA): por eso se separa lo cobrado de lo no cobrado.";

        var facturadas = d.Ingresos.Where(f => Fechada(f) && !Nota(f)).ToList();
        var notas = d.Ingresos.Where(f => Fechada(f) && Nota(f)).ToList();
        var cobradas = d.Ingresos.Where(f => DelMes(f, "base") != 0).ToList();
        dto.Ingresos.Add(Grupo("facturados", "Ingresos facturados en el mes", "Todas las facturas de ingreso que emitiste con fecha del mes (sin IVA).", facturadas, f => f.Base));
        dto.Ingresos.Add(Grupo("notas", "(−) Notas de crédito del mes", "Descuentos, devoluciones y bonificaciones que diste.", notas, f => f.Base));
        dto.Ingresos.Add(Grupo("cobranza_mes", "Cobranza de facturas del mes", "Lo cobrado en el mes de facturas del mismo mes.",
            cobradas.Where(Fechada).ToList(), f => DelMes(f, "base")));
        dto.Ingresos.Add(Grupo("cobranza_anterior", "Cobranza de facturas de meses anteriores", "Complementos de pago o cobros en el banco de facturas a crédito de antes.",
            cobradas.Where(f => !Fechada(f)).ToList(), f => DelMes(f, "base")));
        dto.Ingresos.Add(Grupo("no_cobrados", nominal ? "Ingresos no cobrados (sí cuentan en persona moral)" : "Ingresos no cobrados (no se toman para el cálculo)",
            "Facturas del mes a crédito (PPD) sin cobro, o cobradas solo en parte.",
            d.Ingresos.Where(f => Fechada(f) && f.Estado is "por_cobrar" or "cobro_parcial").ToList(), f => f.Base - DelMes(f, "base")));
        dto.Ingresos.Add(Grupo("no_cuentan", "No se toman para el cálculo", "Notas que aplican un anticipo o rebajan una factura PPD (su complemento ya paga el neto) y otras que no cuentan.",
            d.Ingresos.Where(f => Fechada(f) && f.Estado == "no_cuenta").ToList(), f => f.Base));
        dto.Ingresos.Add(Grupo("calculo", nominal ? "= Ingresos que entran al cálculo (facturados)" : "= Ingresos que entran al cálculo (cobrados)",
            "Lo que suma al pago provisional de este mes.", cobradas, f => DelMes(f, "base")));

        var recibidas = d.Deducciones.Where(Fechada).ToList();
        dto.Egresos.Add(Grupo("recibidos", "Egresos recibidos en el mes", "Todas las facturas que te emitieron con fecha del mes (sin IVA), y la nómina.", recibidas, f => f.Base));
        dto.Egresos.Add(Grupo("deducibles", "Egresos deducibles", "Lo que se dedujo en el mes: pagado y con requisitos (incluye pagos de facturas de meses anteriores).",
            d.Deducciones.Where(f => DelMes(f, "deducible") != 0).ToList(), f => DelMes(f, "deducible")));
        dto.Egresos.Add(Grupo("no_deducibles", "Egresos no deducibles", "No se tomaron o solo en parte: cada factura dice por qué y, si se puede, cómo corregirlo.",
            d.Deducciones.Where(f => f.Estado is "no_considerada" or "parcial" && (Fechada(f) || f.Meses.Contains(periodo))).ToList(),
            f => f.Base - DelMes(f, "deducible")));
        dto.Egresos.Add(Grupo("pendientes", "Pendientes (no se toman todavía)", "A crédito sin pagar, pagadas en parte o esperando una respuesta.",
            d.Deducciones.Where(f => Fechada(f) && f.Estado is "por_definir" or "pago_parcial" && DelMes(f, "deducible") == 0).ToList(), f => f.Base));
    }

    private static GrupoDeFacturasDto Grupo(string clave, string titulo, string descripcion, List<FacturaDelCalculo> facturas, Func<FacturaDelCalculo, decimal> importe,
        Func<FacturaDelCalculo, Clase>? clasificar = null)
    {
        FacturaResumenDto Resumen(FacturaDelCalculo f) => new()
        {
            Uuid = f.Uuid, Fecha = f.Fecha, Rfc = f.Rfc, Nombre = f.Nombre, Concepto = f.Concepto, Total = f.Total,
            Importe = Math.Round(importe(f), 2), Estado = f.Estado,
            Motivo = f.Motivos.Select(m => m.Hipotesis).FirstOrDefault(),
        };
        var lista = facturas.Select(Resumen).OrderByDescending(f => Math.Abs(f.Importe)).ToList();
        var grupo = new GrupoDeFacturasDto { Clave = clave, Titulo = titulo, Descripcion = descripcion, Facturas = lista, Importe = lista.Sum(f => f.Importe) };
        if (clasificar is not null)
        {
            grupo.Subgrupos = facturas.GroupBy(clasificar)
                .OrderBy(g => g.Key.Orden)
                .Select(g =>
                {
                    var fs = g.Select(Resumen).OrderByDescending(f => Math.Abs(f.Importe)).ToList();
                    return new GrupoDeFacturasDto { Clave = g.Key.Clave, Titulo = g.Key.Titulo, Descripcion = g.Key.Descripcion, Facturas = fs, Importe = fs.Sum(f => f.Importe) };
                }).ToList();
        }

        return grupo;
    }

    /// <summary>Una clase de facturas dentro de un grupo (orden en que se enseña).</summary>
    private sealed record Clase(int Orden, string Clave, string Titulo, string Descripcion);

    /// <summary>Ingresos: de contado, a crédito con complemento, cobros parciales o notas de crédito.</summary>
    private static Clase ComoSeCobro(FacturaDelCalculo f, bool nominal) => f switch
    {
        _ when f.Estado == "nota_de_credito" || f.Tipo.StartsWith("Egreso", StringComparison.OrdinalIgnoreCase) =>
            new(4, "notas", "Notas de crédito y devoluciones", "Rebajan tus ingresos."),
        _ when f.Estado == "cobro_parcial" => new(3, "parcial", "Cobros parciales", "Facturas a crédito de las que cobraste una parte: cuenta solo lo cobrado."),
        _ when f.Metodo == "PPD" => nominal
            ? new(2, "ppd", "A crédito (PPD)", "Facturas a crédito: en persona moral cuentan al facturarse.")
            : new(2, "ppd", "A crédito (PPD) cobradas con complemento de pago", "Cuentan cuando se cobran: llegó su complemento de pago o el cobro en el banco."),
        _ when f.Metodo == "PUE" => new(1, "pue", "De contado (PUE)", "Se pagaron en una sola exhibición al facturarse."),
        _ => new(5, "otros", "Otros", ""),
    };

    /// <summary>IVA cobrado: por tasa (la que resulta de IVA ÷ base).</summary>
    private static Clase PorTasa(FacturaDelCalculo f)
    {
        var tasa = f.Base == 0 ? 0 : Math.Abs(f.Iva / f.Base);
        return tasa switch
        {
            > 0.15m => new(1, "16", "Tasa 16 %", ""),
            > 0.07m and < 0.09m => new(2, "8", "Tasa 8 % (región fronteriza)", ""),
            0 => new(3, "0", "Tasa 0 % o exentas", "No causan IVA a pagar."),
            _ => new(4, "otras", "Otras tasas o mixtas", "Facturas con conceptos a distintas tasas."),
        };
    }

    /// <summary>Gastos autorizados: por el uso del CFDI (catálogo c_UsoCFDI del SAT) o nómina.</summary>
    private static Clase TipoDeGasto(FacturaDelCalculo f)
    {
        var uso = (f.Uso ?? "").Trim().ToUpperInvariant();
        return f switch
        {
            _ when f.Tipo.StartsWith("N", StringComparison.OrdinalIgnoreCase) => new(3, "nomina", "Nómina", "Lo que pagaste a tus trabajadores (recibos de nómina)."),
            _ when f.Estado == "nota_de_credito" || f.Tipo.StartsWith("Egreso", StringComparison.OrdinalIgnoreCase) =>
                new(7, "notas", "Notas de crédito de tus proveedores", "Rebajan tus compras o gastos."),
            _ when uso == "G01" => new(1, "mercancia", "Compras de mercancía (uso G01)", "Lo que compras para vender o producir."),
            _ when uso == "G03" => new(2, "gastos", "Gastos en general (uso G03)", "Renta, luz, teléfono, papelería, servicios…"),
            _ when uso == "G02" => new(6, "devoluciones", "Devoluciones, descuentos o bonificaciones (uso G02)", ""),
            _ when uso.StartsWith('I') => new(4, "inversiones", "Inversiones (usos I01 a I08)", "Activo fijo: se deducen poco a poco (depreciación)."),
            _ when uso.StartsWith('D') => new(5, "personales", "Deducciones personales (usos D01 a D10)", "Cuentan en tu declaración anual, no en el pago del mes."),
            _ => new(8, "otros", uso.Length > 0 ? $"Otros usos del CFDI ({uso})" : "Sin uso del CFDI", ""),
        };
    }

    /// <summary>No autorizadas: por el motivo (requisito que se puede corregir, ley, personal…).</summary>
    private static Clase PorQueNo(FacturaDelCalculo f)
    {
        if (f.Estado == "parcial")
        {
            return new(1, "parcial", "Deducibles solo en parte", "Una parte sí cuenta; la otra la topa la ley o le falta un requisito.");
        }

        return f.Motivos.Select(m => m.Clase).FirstOrDefault() switch
        {
            "requisito" => new(2, "requisito", "Por un requisito (se puede corregir)", "A la factura o al pago les falta algo; cada una dice cómo corregirlo."),
            "ley" => new(3, "ley", "No deducibles por ley", "Aunque tengas la factura, la ley no permite deducirlas."),
            "personal" => new(4, "personal", "Gastos personales", "No son del negocio."),
            "inversion" => new(5, "inversion", "Inversiones", "Se deducen poco a poco (depreciación), no en el mes."),
            "indispensable" => new(6, "indispensable", "No indispensables para tu actividad", "No se ve su relación con lo que haces; si sí la tiene, dila."),
            "revisar" => new(7, "revisar", "Por revisar", "Falta una respuesta tuya o del despacho."),
            _ => new(8, "otros", "Otros motivos", ""),
        };
    }

    /// <summary>Por definir: a crédito sin pagar, pagadas en parte o esperando una respuesta.</summary>
    private static Clase QueFalta(FacturaDelCalculo f) => f switch
    {
        _ when f.Estado == "pago_parcial" => new(2, "pago_parcial", "Pagadas en parte", "Cuenta lo pagado; el resto cuando lo pagues."),
        _ when f.Metodo == "PPD" => new(1, "ppd", "A crédito (PPD) sin pagar", "Cuentan cuando pagues y llegue su complemento de pago."),
        _ => new(3, "respuesta", "Esperando una respuesta", "Falta decir para qué fue o cómo se pagó."),
    };

    // ------------------------------------------------------------------------------------------- una factura

    public async Task<FacturaExplicadaDto> GetFacturaAsync(Guid organizacionId, int anio, int mes, string uuid)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        Validar(anio, mes);
        var (_, resultado) = await CalculoAsync(organizacionId, anio, mes);
        var u = (uuid ?? "").Trim().ToUpperInvariant();
        var d = resultado?.Detalle ?? throw new UserFriendlyException("El cálculo de este mes todavía no está listo; intenta en un momento.");
        var ingreso = d.Ingresos.FirstOrDefault(f => f.Uuid == u);
        var factura = ingreso ?? d.Deducciones.FirstOrDefault(f => f.Uuid == u)
                      ?? throw new EntityNotFoundException(typeof(FacturaDelCalculo), u);
        var dto = new FacturaExplicadaDto
        {
            Factura = factura,
            Lado = ingreso != null ? "ingreso" : "deduccion",
            Regimen = resultado.Regimen.Nombre is { Length: > 0 } n ? $"{resultado.Regimen.Principal} {n}" : resultado.Regimen.Principal,
            Resumen = Resumen(factura, ingreso != null, d.Clase),
        };
        if (u.Length > 0)
        {
            var docs = await _documentos.GetListAsync(x => x.OrganizacionId == organizacionId && x.Uuid == u);
            var doc = docs.FirstOrDefault(x => x.Tipo == TipoDeDocumento.Cfdi && !x.TipoMime.Contains("pdf", StringComparison.OrdinalIgnoreCase))
                      ?? docs.FirstOrDefault(x => !x.TipoMime.Contains("pdf", StringComparison.OrdinalIgnoreCase));
            var pdf = docs.FirstOrDefault(x => x.TipoMime.Contains("pdf", StringComparison.OrdinalIgnoreCase));
            if (doc != null)
            {
                dto.Origen = new OrigenDeFacturaDto
                {
                    DocumentoId = doc.Id, Archivo = doc.NombreOriginal, EntroUtc = doc.CreationTime, EstatusSat = doc.EstatusSat,
                    EstatusSatUtc = doc.EstatusSatUtc, Quien = await QuienAsync(doc.CreatorId), PdfId = pdf?.Id,
                };
            }

            // Dónde quedó en la contabilidad: las pólizas del año con este UUID (número, fecha y cuentas). Solo el despacho.
            if ((await _autorizador.QuienMiraAsync()).Equipo)
            {
                var polizas = await LazyServiceProvider.LazyGetRequiredService<IRepository<PolizasDelMes, Guid>>()
                    .GetListAsync(p => p.OrganizacionId == organizacionId && p.Anio == anio);
                dto.Polizas = polizas.OrderBy(p => p.Mes)
                    .SelectMany(p => AuxiliarContable.Sistema.BitacoraFiscalAppService.Renglones(p.Mes, p.Resultado))
                    .Where(r => string.Equals(r.Uuid, u, StringComparison.OrdinalIgnoreCase))
                    .Take(200)
                    .ToList();
            }
        }

        return dto;
    }

    private static string Resumen(FacturaDelCalculo f, bool ingreso, string clase)
    {
        string Pesos(decimal v) => v.ToString("C", Mx);
        string Meses() => f.Meses.Count == 0 ? "" : " (" + string.Join(", ", f.Meses.Select(m => NombreDelMes(int.Parse(m[..4]), int.Parse(m[5..])))) + ")";
        if (ingreso)
        {
            return f.Estado switch
            {
                "cobrada" or "cobro_parcial" when f.Acumulable != 0 => $"Se acumuló como ingreso: {Pesos(f.Acumulable)} sin IVA{Meses()}."
                    + (f.Estado == "cobro_parcial" ? " Solo lo cobrado; el resto contará cuando lo cobres." : ""),
                "facturada" => $"Se acumuló como ingreso al facturarse: {Pesos(f.Acumulable)} sin IVA (art. 14 LISR, personas morales).",
                "por_cobrar" => "Todavía no se acumula: es una factura a crédito (PPD) sin cobro. Cuenta cuando la cobres y emitas su complemento de pago (art. 102 LISR).",
                "nota_de_credito" => $"Nota de crédito: rebaja tus ingresos en {Pesos(-f.Acumulable)}.",
                "no_cuenta" => "Esta nota de crédito no mueve tus ingresos: " + (f.Motivos.FirstOrDefault()?.Hipotesis ?? "el complemento de la factura ya paga el saldo neto."),
                _ => "Factura emitida.",
            };
        }

        var inicio = f.Estado switch
        {
            "considerada" => $"Se consideró deducible: {Pesos(f.Deducible)}{Meses()}.",
            "pago_parcial" => $"Se dedujo solo lo pagado: {Pesos(f.Deducible)}{Meses()}; el resto contará cuando se pague.",
            "parcial" => $"Se dedujo solo en parte: {Pesos(f.Deducible)} de {Pesos(f.Base)}.",
            "no_considerada" => "No se consideró deducible.",
            "por_definir" => f.Metodo == "PPD" && f.Deducible == 0
                ? "Todavía no cuenta: es una factura a crédito (PPD) sin pago. Se deduce cuando la pagues y el proveedor emita su complemento de pago (arts. 27-VIII y 105-I LISR)."
                : "Está pendiente por definir: hace falta un dato para saber si cuenta.",
            _ => "",
        };
        if (clase == "pm")
        {
            inicio += " En los pagos provisionales de una persona moral no se restan deducciones; cuenta en la anual.";
        }
        else if (clase == "resico_pf")
        {
            inicio += " En RESICO no se restan deducciones para el ISR; sí cuenta para el IVA acreditable.";
        }

        return inicio;
    }

    private async Task<string> QuienAsync(Guid? creador)
    {
        if (creador == null)
        {
            return "entró de forma automática (descarga del SAT o herramienta del despacho)";
        }

        if (creador == CurrentUser.Id)
        {
            return "la subiste tú";
        }

        var u = await _usuarios.FindAsync(creador.Value);
        var nombre = u == null ? null : $"{u.Name} {u.Surname}".Trim();
        return $"la subió {(string.IsNullOrWhiteSpace(nombre) ? u?.UserName ?? "otra persona" : nombre)}";
    }

    // ------------------------------------------------------------------------------------------- pestañas contables

    public async Task<RubrosContablesDto> GetRubrosAsync(Guid organizacionId, int anio, int mes, string seccion)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        Validar(anio, mes);
        return await _hoja.RubrosAsync(organizacionId, anio, mes, seccion);
    }

    public async Task<CuentaContableDto> GetCuentaAsync(Guid organizacionId, int anio, int mes, string cuenta)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        Validar(anio, mes);
        return await _hoja.CuentaAsync(organizacionId, anio, mes, cuenta);
    }

    // ------------------------------------------------------------------------------------------- póliza y soporte

    public async Task<PolizaDetalladaDto> GetPolizaAsync(Guid organizacionId, int anio, int mes, string poliza)
    {
        var p = await PolizaAsync(organizacionId, anio, mes, poliza);
        var dto = new PolizaDetalladaDto
        {
            Poliza = $"{p.Tipo} {p.Numero}", Tipo = p.Tipo, Numero = p.Numero, Fecha = p.Fecha, Concepto = p.Concepto, Uuid = p.Uuid, Rfc = p.Rfc,
            Total = p.Total, Forma = p.Forma,
            Renglones = p.Movimientos.Select(m => new RenglonDePolizaDto
            {
                Cuenta = m.Cuenta, Nombre = HojaContable.DelCatalogo(m.Cuenta)?.Nombre ?? m.Nombre, Texto = m.Texto, Debe = m.Debe, Haber = m.Haber,
            }).ToList(),
        };
        dto.TotalDebe = Math.Round(dto.Renglones.Sum(r => r.Debe), 2);
        dto.TotalHaber = Math.Round(dto.Renglones.Sum(r => r.Haber), 2);
        dto.Cuadra = dto.TotalDebe == dto.TotalHaber;
        return dto;
    }

    public async Task<SoporteDePolizaDto> GetSoporteDePolizaAsync(Guid organizacionId, int anio, int mes, string poliza)
    {
        var p = await PolizaAsync(organizacionId, anio, mes, poliza);
        var dto = new SoporteDePolizaDto { Poliza = $"{p.Tipo} {p.Numero}" };
        var operaciones = LazyServiceProvider.LazyGetRequiredService<IRepository<Operacion, Guid>>();

        // La operación de donde salió: por su id (pólizas de operación) o, si no, por el folio fiscal.
        Operacion? o = null;
        if (Guid.TryParse(p.Operacion, out var oid))
        {
            o = await operaciones.FirstOrDefaultAsync(x => x.Id == oid && x.OrganizacionId == organizacionId);
        }

        var uuid = p.Uuid?.Trim().ToUpperInvariant();
        if (o is null && !string.IsNullOrEmpty(uuid))
        {
            o = await operaciones.FirstOrDefaultAsync(x => x.OrganizacionId == organizacionId && x.Uuid == uuid);
        }

        if (o is not null)
        {
            await DeLaOperacionAsync(organizacionId, dto, o);
            return dto;
        }

        if (!string.IsNullOrEmpty(uuid))
        {
            // Una factura que se contabilizó sola (sin operación amarrada todavía).
            var doc = await _documentos.FirstOrDefaultAsync(d => d.OrganizacionId == organizacionId && d.Uuid == uuid);
            dto.Origen = "factura";
            dto.Explicacion = "Sale de la factura; todavía no tiene amarrados su pago ni su control interno.";
            dto.Patas.Add(await PataAsync(organizacionId, "Factura", doc is null ? EstadoDePata.Pendiente : EstadoDePata.Ligada, uuid, doc?.Id, conFactura: true));
            return dto;
        }

        (dto.Origen, dto.Explicacion) = p.Operacion switch
        {
            var x when x.StartsWith("nomina", StringComparison.OrdinalIgnoreCase) => ("nomina", $"Póliza de la nómina ({x[6..].Trim()}): sale de los recibos del periodo, en «Nómina»."),
            "cierre" => ("cierre", "Póliza de cierre del ejercicio: cancela las cuentas de resultados contra el resultado del ejercicio."),
            _ => ("otro", "Póliza que hizo el despacho o el sistema sin un documento amarrado."),
        };
        return dto;
    }

    public async Task<SoporteDePolizaDto> GetSoporteDeFacturaAsync(Guid organizacionId, string uuid)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        var u = (uuid ?? "").Trim().ToUpperInvariant();
        var dto = new SoporteDePolizaDto { Poliza = "" };
        var o = u.Length == 0 ? null : await LazyServiceProvider.LazyGetRequiredService<IRepository<Operacion, Guid>>()
            .FirstOrDefaultAsync(x => x.OrganizacionId == organizacionId && x.Uuid == u);
        if (o is not null)
        {
            await DeLaOperacionAsync(organizacionId, dto, o);
            return dto;
        }

        var doc = await _documentos.FirstOrDefaultAsync(d => d.OrganizacionId == organizacionId && d.Uuid == u);
        dto.Origen = "factura";
        dto.Explicacion = "Todavía no tiene amarrados su pago ni su control interno.";
        dto.Patas.Add(await PataAsync(organizacionId, "Factura", doc is null ? EstadoDePata.Pendiente : EstadoDePata.Ligada, u, doc?.Id, conFactura: true));
        return dto;
    }

    /// <summary>La operación con sus tres patas (factura, transacción y control interno) y sus archivos.</summary>
    private async Task DeLaOperacionAsync(Guid organizacionId, SoporteDePolizaDto dto, Operacion o)
    {
        dto.Origen = "operacion";
        dto.Explicacion = $"Sale de la operación del {o.Fecha:dd/MM/yyyy}: lo que se usó para registrarla.";
        dto.Fecha = o.Fecha;
        dto.Sentido = o.Sentido == SentidoDeOperacion.Entrada ? "cobro" : "pago";
        dto.Importe = o.Importe;
        dto.Descripcion = o.Descripcion;
        dto.Contraparte = o.Contraparte;
        dto.Patas.Add(await PataAsync(organizacionId, "Factura", o.FacturaEstado, o.Uuid ?? o.FacturaMotivo, o.FacturaDocumentoId, conFactura: true));
        var forma = o.TransaccionForma switch
        {
            FormaDeTransaccion.Efectivo => "Efectivo",
            FormaDeTransaccion.Credito => "A crédito",
            FormaDeTransaccion.Banco => o.ClaveDeMovimiento != null ? "Banco (conciliada con el estado de cuenta)" : "Banco",
            _ => null,
        };
        dto.Patas.Add(await PataAsync(organizacionId, "Transacción", o.TransaccionEstado,
            string.Join(" · ", new[] { forma, o.Referencia, o.TransaccionMotivo }.Where(x => !string.IsNullOrWhiteSpace(x))), o.TransaccionDocumentoId));
        dto.Patas.Add(await PataAsync(organizacionId, "Control interno", o.ControlEstado, o.ControlMotivo, o.ControlDocumentoId));
    }

    private async Task<PolizaContable> PolizaAsync(Guid organizacionId, int anio, int mes, string poliza)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        Validar(anio, mes);
        return await _hoja.PolizaAsync(organizacionId, anio, mes, poliza)
               ?? throw new UserFriendlyException($"No encontré la póliza «{poliza}» de ese mes.");
    }

    private async Task<PataDelSoporteDto> PataAsync(Guid organizacionId, string que, EstadoDePata estado, string? detalle, Guid? documentoId, bool conFactura = false)
    {
        var pata = new PataDelSoporteDto
        {
            Que = que,
            Estado = estado switch { EstadoDePata.Ligada => "ligada", EstadoDePata.NoHay => "no_hay", _ => "pendiente" },
            Detalle = string.IsNullOrWhiteSpace(detalle) ? null : detalle,
        };
        if (documentoId is not { } id || await _documentos.FirstOrDefaultAsync(d => d.Id == id && d.OrganizacionId == organizacionId) is not { } d)
        {
            return pata;
        }

        pata.DocumentoId = d.Id;
        pata.Archivo = d.NombreOriginal;
        pata.TipoMime = d.TipoMime;
        if (conFactura && (d.TipoMime.Contains("xml", StringComparison.OrdinalIgnoreCase) || d.NombreOriginal.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)))
        {
            try
            {
                var almacen = LazyServiceProvider.LazyGetRequiredService<AlmacenDeDocumentos>();
                if (Carpeta.FacturaParaImprimir.Leer(await almacen.LeerAsync(d)) is { } f)
                {
                    pata.Factura = new FacturaDelSoporteDto
                    {
                        Serie = f.Serie, Folio = f.Folio, Fecha = f.Fecha, Tipo = f.TipoLegible, EmisorRfc = f.EmisorRfc, EmisorNombre = f.EmisorNombre,
                        ReceptorRfc = f.ReceptorRfc, ReceptorNombre = f.ReceptorNombre, SubTotal = f.SubTotal, Total = f.Total, FormaPago = f.FormaPago,
                        MetodoPago = f.MetodoPago,
                        Conceptos = f.Conceptos.Take(10).Select(c => $"{c.Cantidad} × {c.Descripcion} — {c.Importe}").ToList(),
                    };
                }
            }
            catch (AbpException)
            {
                // El archivo no está: se queda sin el resumen.
            }
        }

        return pata;
    }

    // ------------------------------------------------------------------------------------------- pagos

    public async Task<PagoDeObligacionDto> RegistrarPagoAsync(Guid organizacionId, RegistrarPagoDto dto)
    {
        await ExigirEquipoAsync(organizacionId);
        Validar(dto.Anio, dto.Mes);
        if (!ObligacionesFiscales.Claves.Contains(dto.Clave))
        {
            throw new UserFriendlyException("Obligación no válida.");
        }

        if (dto.FechaDePago.Date > Clock.Now.Date)
        {
            throw new UserFriendlyException("La fecha del pago no puede ser futura.");
        }

        var p = await _pagos.InsertAsync(new PagoDeObligacion(GuidGenerator.Create(), organizacionId, dto.Anio, dto.Mes, dto.Clave, dto.Importe,
            dto.FechaDePago, dto.Nota), autoSave: true);
        return ADto(p);
    }

    public async Task BorrarPagoAsync(Guid organizacionId, Guid pagoId)
    {
        await ExigirEquipoAsync(organizacionId);
        var p = await _pagos.FirstOrDefaultAsync(x => x.Id == pagoId && x.OrganizacionId == organizacionId)
                ?? throw new EntityNotFoundException(typeof(PagoDeObligacion), pagoId);
        await _pagos.DeleteAsync(p, autoSave: true);
    }

    private async Task ExigirEquipoAsync(Guid organizacionId)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        if (!(await _autorizador.QuienMiraAsync()).Equipo)
        {
            throw new AbpAuthorizationException("Los pagos los registra el despacho.");
        }
    }

    // ------------------------------------------------------------------------------------------- ayudas

    /// <summary>El cálculo guardado del mes; si no lo hay, es de otro perfil o no trae el detalle, se pide de nuevo.</summary>
    private async Task<(ImpuestosDelMes Fila, PagosProvisionales? Resultado)> CalculoAsync(Guid organizacionId, int anio, int mes)
    {
        var ya = Clock.Now.ToUniversalTime() - ActualizadorDeImpuestos.Espera;
        var fila = await _calculadora.FilaAsync(organizacionId, anio, mes, ya);
        var resultado = fila.Resultado == null ? null : JsonSerializer.Deserialize<PagosProvisionales>(fila.Resultado);
        if (!fila.PorActualizar && (resultado?.Detalle == null && fila.Error == null
                                    || fila.HuellaDelPerfil != (await _calculadora.PerfilAsync(organizacionId)).Huella))
        {
            fila.Pedir(ya);
            await _impuestos.UpdateAsync(fila, autoSave: true);
        }

        return (fila, resultado);
    }

    private static PagoDeObligacionDto ADto(PagoDeObligacion p) => new()
    {
        Id = p.Id, Anio = p.Anio, Mes = p.Mes, Clave = p.Clave, Importe = p.Importe, FechaDePago = p.FechaDePago, Nota = p.Nota,
    };

    private static void Validar(int anio, int mes)
    {
        if (mes is < 1 or > 12 || anio is < 2000 or > 2100)
        {
            throw new UserFriendlyException("Mes no válido.");
        }
    }

    private static string Periodo(int anio, int mes) => $"{anio:0000}-{mes:00}";

    /// <summary>Meses o fracción desde el día siguiente al límite hasta hoy (hasta cinco años).</summary>
    public static int MesesDeMora(DateTime limite, DateTime pago)
    {
        if (pago <= limite)
        {
            return 0;
        }

        var n = (pago.Year - limite.Year) * 12 + pago.Month - limite.Month + (pago.Day > limite.Day ? 1 : 0);
        return Math.Clamp(n, 1, 60);
    }

    private static int Mes(string periodo) => int.Parse(periodo[5..7], CultureInfo.InvariantCulture);

    /// <summary>El día límite (17 si no se dice otro) del mes siguiente; si cae en sábado o domingo, el lunes (art. 12 CFF).</summary>
    public static DateTime Limite(int anio, int mes, int dia = 17)
    {
        var d = new DateTime(anio, mes, 1).AddMonths(1);
        d = d.AddDays(Math.Min(dia, DateTime.DaysInMonth(d.Year, d.Month)) - 1);
        return d.DayOfWeek switch { DayOfWeek.Saturday => d.AddDays(2), DayOfWeek.Sunday => d.AddDays(1), _ => d };
    }

    private static string NombreDelMes(int anio, int mes)
    {
        if (mes > 12)
        {
            (anio, mes) = (anio + 1, mes - 12);
        }

        return $"{Mx.DateTimeFormat.GetMonthName(mes)} de {anio}";
    }

    private static string Primera(string s) => s.Length == 0 ? s : char.ToUpper(s[0], Mx) + s[1..];

    private static string Normal(string s) =>
        new string(s.Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray()).ToLowerInvariant().Trim();
}

/// <summary>Las obligaciones que maneja la hoja concentrado.</summary>
public static class ObligacionesFiscales
{
    public static readonly IReadOnlySet<string> Claves =
        new HashSet<string> { "isr", "iva", "ieps", "ret_isr", "ret_iva", "ret_isr_salarios", "imss", "infonavit", "isn" };
}
