using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using AuxiliarContable.Documentos;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Linq;

namespace AuxiliarContable.Contabilidad;

/// <summary>
/// El cliente sube la transferencia el día 1 y la factura el día 8 (pedido 30-nov-2026). Al subir una factura o un
/// comprobante de pago se busca su pareja en lo que ya subió: si hay UNA con el mismo importe en fechas cercanas, se
/// amarran solas; si hay varias, o el comprobante no trae importe, se dice cuáles pueden ser para que el asistente pregunte
/// (y amarre con lo que le confirmen). Nunca se adivina entre dos.
/// </summary>
public class ParejaDeLoSubido : ITransientDependency
{
    /// <summary>Hasta cuántos días antes de la factura puede estar su pago (anticipo, transferencia antes de facturar).</summary>
    public const int DiasAntes = 45;

    /// <summary>Hasta cuántos días después.</summary>
    public const int DiasDespues = 15;

    private static readonly CultureInfo Mx = CultureInfo.GetCultureInfo("es-MX");

    private readonly IRepository<Operacion, Guid> _operaciones;
    private readonly RegistroDeOperaciones _registro;
    private readonly GestorDePeriodos _periodos;
    private readonly IAsyncQueryableExecuter _consultas;

    public ParejaDeLoSubido(IRepository<Operacion, Guid> operaciones, RegistroDeOperaciones registro, GestorDePeriodos periodos,
        IAsyncQueryableExecuter consultas)
    {
        _operaciones = operaciones;
        _registro = registro;
        _periodos = periodos;
        _consultas = consultas;
    }

    /// <summary>Lo que pasó, para el aviso de la subida (lo lee la persona y el asistente); null si no hay pareja.</summary>
    public async Task<string?> BuscarAsync(Guid organizacionId, Documento documento)
    {
        if (documento.Tipo is not (TipoDeDocumento.Cfdi or TipoDeDocumento.ComprobanteDePago))
        {
            return null;
        }

        var o = await _registro.DeDocumentoAsync(organizacionId, documento, await _registro.RfcAsync(organizacionId));
        if (o == null)
        {
            return null;
        }

        var desde = o.Fecha.AddDays(-DiasAntes);
        var hasta = o.Fecha.AddDays(DiasDespues);
        var q = (await _operaciones.GetQueryableAsync()).Where(x => x.OrganizacionId == organizacionId && x.Id != o.Id
                                                                   && x.Fecha >= desde && x.Fecha <= hasta);
        if (documento.Tipo == TipoDeDocumento.Cfdi)
        {
            // Una factura con importe y sin pago: su pareja es un pago sin factura.
            if (o.TransaccionEstado != EstadoDePata.Pendiente || o.Importe is not { } importe || importe <= 0)
            {
                return null;
            }

            var pagos = await _consultas.ToListAsync(q.Where(x => x.FacturaEstado == EstadoDePata.Pendiente
                                                                  && x.TransaccionEstado == EstadoDePata.Ligada));
            var exactos = pagos.Where(p => p.Sentido == o.Sentido && p.Importe is { } i && Math.Abs(i - importe) <= 0.01m).ToList();
            if (exactos.Count == 1 && await AbiertoAsync(organizacionId, exactos[0]))
            {
                var pago = exactos[0];
                await _registro.JuntarEnAsync(pago, o);
                return $"Se amarró sola con el pago {Describir(pago)}: mismo importe y fecha cercana. Esa operación ya tiene factura y pago.";
            }

            var posibles = exactos.Count > 1
                ? exactos
                : pagos.Where(p => p.Importe is null || Math.Abs(p.Importe.Value - importe) <= Math.Max(1m, importe * 0.02m)).ToList();
            return posibles.Count == 0
                ? null
                : $"Puede ser del pago {string.Join(" o del pago ", posibles.OrderBy(p => p.Fecha).Take(3).Select(Describir))}. " +
                  "No se amarró sola: confirma cuál es (o revisa lo pendiente en «Operaciones»).";
        }

        // Un comprobante de pago (sin importe leído): su pareja es una factura sin pago. Siempre se pregunta.
        if (o.FacturaEstado != EstadoDePata.Pendiente)
        {
            return null;
        }

        var facturas = await _consultas.ToListAsync(q.Where(x => x.FacturaEstado == EstadoDePata.Ligada
                                                                 && x.TransaccionEstado == EstadoDePata.Pendiente));
        return facturas.Count == 0
            ? null
            : $"Puede ser el pago de la factura {string.Join(" o de la factura ", facturas.OrderBy(f => f.Fecha).Take(3).Select(Describir))}. " +
              "No se amarró sola (el comprobante no trae importe leído): confirma de cuál es.";
    }

    private async Task<bool> AbiertoAsync(Guid organizacionId, Operacion o) =>
        !await _periodos.EstaCerradoAsync(organizacionId, o.Fecha.Year, o.Fecha.Month);

    private static string Describir(Operacion o) =>
        $"del {o.Fecha:dd/MM/yyyy} «{o.Contraparte ?? o.Descripcion}» por " +
        (o.Importe is { } i ? i.ToString("C2", Mx) : "importe sin leer");
}
