using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using AuxiliarContable.Autorizacion;
using AuxiliarContable.MotorFiscal;
using AuxiliarContable.Proveedores;
using AuxiliarContable.Documentos;
using AuxiliarContable.Organizaciones;
using AuxiliarContable.PerfilesFiscales;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Linq;

namespace AuxiliarContable.LibrosContables;

[Authorize]
public class LibrosContablesAppService : AuxiliarContableAppService, ILibrosContablesAppService
{
    private readonly Autorizador _autorizador;
    private readonly IRepository<Documento, Guid> _documentos;
    private readonly AlmacenDeDocumentos _almacen;
    private readonly IRepository<PerfilFiscal, Guid> _perfiles;
    private readonly IRepository<PolizaManual, Guid> _manuales;
    private readonly IRepository<RenglonDeCfdi, Guid> _renglones;
    private readonly LectorDeRenglones _lector;
    private readonly IAsyncQueryableExecuter _ejecutor;

    public LibrosContablesAppService(Autorizador autorizador, IRepository<Documento, Guid> documentos, AlmacenDeDocumentos almacen,
        IRepository<PerfilFiscal, Guid> perfiles, IRepository<PolizaManual, Guid> manuales, IRepository<RenglonDeCfdi, Guid> renglones,
        LectorDeRenglones lector, IAsyncQueryableExecuter ejecutor)
    {
        _autorizador = autorizador;
        _documentos = documentos;
        _almacen = almacen;
        _perfiles = perfiles;
        _manuales = manuales;
        _renglones = renglones;
        _lector = lector;
        _ejecutor = ejecutor;
    }

    private async Task ExigirEquipoAsync(Guid organizacionId, AccionEnOrganizacion accion)
    {
        await _autorizador.ExigirAsync(organizacionId, accion);
        if (!(await _autorizador.QuienMiraAsync()).Equipo)
        {
            throw new AbpAuthorizationException("La contabilidad formal es del despacho.");
        }
    }

    // ---------- Pólizas a mano ----------

    public static readonly string[] Tipos = ["Diario", "Ingresos", "Egresos"];

    /// <summary>Los números de las pólizas a mano empiezan aquí para no chocar con los del motor.</summary>
    public const int PrimerNumero = 1001;

    public async Task<List<PolizaManualDto>> GetPolizasManualesAsync(Guid organizacionId, int anio, int mes)
    {
        await ExigirEquipoAsync(organizacionId, AccionEnOrganizacion.Ver);
        var lista = await _manuales.GetListAsync(p => p.OrganizacionId == organizacionId && p.Anio == anio && (mes == 0 || p.Mes == mes));
        return lista.OrderBy(p => p.Fecha).ThenBy(p => p.Tipo).ThenBy(p => p.Numero).Select(Dto).ToList();
    }

    public async Task<PolizaManualDto> GuardarPolizaAsync(Guid organizacionId, GuardarPolizaManualDto input)
    {
        await ExigirEquipoAsync(organizacionId, AccionEnOrganizacion.Subir);
        if (!DateOnly.TryParseExact(input.Fecha?.Trim() ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha))
        {
            throw new UserFriendlyException("La fecha de la póliza va como AAAA-MM-DD.");
        }

        var tipo = Tipos.FirstOrDefault(t => string.Equals(t, input.Tipo?.Trim(), StringComparison.OrdinalIgnoreCase))
            ?? throw new UserFriendlyException("El tipo de póliza es Diario, Ingresos o Egresos.");
        var movimientos = Limpiar(input.Movimientos);
        var error = Validar(movimientos);
        if (error != null)
        {
            throw new UserFriendlyException(error);
        }

        var concepto = string.IsNullOrWhiteSpace(input.Concepto) ? "Póliza de " + tipo.ToLowerInvariant() : input.Concepto.Trim();
        var json = JsonSerializer.Serialize(movimientos.Select(m => new MovimientoContable
        {
            Cuenta = m.Cuenta, Nombre = m.Nombre, Texto = m.Texto, Debe = m.Debe, Haber = m.Haber,
        }).ToList());

        PolizaManual poliza;
        if (input.Id is { } id)
        {
            poliza = await _manuales.GetAsync(id);
            if (poliza.OrganizacionId != organizacionId)
            {
                throw new AbpAuthorizationException("La póliza es de otro cliente.");
            }

            var numero = poliza.Tipo == tipo && poliza.Anio == fecha.Year && poliza.Mes == fecha.Month
                ? poliza.Numero : await SiguienteNumeroAsync(organizacionId, tipo, fecha);
            poliza.Cambiar(tipo, numero, fecha, concepto, json);
            await _manuales.UpdateAsync(poliza, autoSave: true);
        }
        else
        {
            poliza = new PolizaManual(GuidGenerator.Create(), organizacionId, tipo, await SiguienteNumeroAsync(organizacionId, tipo, fecha), fecha, concepto, json);
            await _manuales.InsertAsync(poliza, autoSave: true);
        }

        return Dto(poliza);
    }

    public async Task BorrarPolizaAsync(Guid organizacionId, Guid polizaId)
    {
        await ExigirEquipoAsync(organizacionId, AccionEnOrganizacion.Subir);
        var poliza = await _manuales.GetAsync(polizaId);
        if (poliza.OrganizacionId != organizacionId)
        {
            throw new AbpAuthorizationException("La póliza es de otro cliente.");
        }

        await _manuales.DeleteAsync(poliza, autoSave: true);
    }

    private async Task<int> SiguienteNumeroAsync(Guid organizacionId, string tipo, DateOnly fecha)
    {
        var numeros = (await _manuales.GetListAsync(p => p.OrganizacionId == organizacionId && p.Tipo == tipo && p.Anio == fecha.Year && p.Mes == fecha.Month))
            .Select(p => p.Numero).ToList();
        return numeros.Count == 0 ? PrimerNumero : Math.Max(PrimerNumero, numeros.Max() + 1);
    }

    public static List<MovimientoManualDto> Limpiar(IEnumerable<MovimientoManualDto>? movimientos) =>
        (movimientos ?? []).Select(m => new MovimientoManualDto
        {
            Cuenta = (m.Cuenta ?? "").Trim(),
            Nombre = Corto(m.Nombre, 200),
            Texto = Corto(m.Texto, 300),
            Debe = Math.Round(m.Debe, 2),
            Haber = Math.Round(m.Haber, 2),
        }).Where(m => m.Cuenta.Length > 0 || m.Debe != 0 || m.Haber != 0).ToList();

    /// <summary>Null si la póliza se puede guardar; si no, el porqué en palabras.</summary>
    public static string? Validar(List<MovimientoManualDto> movimientos)
    {
        if (movimientos.Count < 2)
        {
            return "La póliza necesita al menos dos movimientos (un cargo y un abono).";
        }

        if (movimientos.Count > 300)
        {
            return "Una póliza a mano admite hasta 300 movimientos.";
        }

        foreach (var (m, i) in movimientos.Select((m, i) => (m, i + 1)))
        {
            if (m.Cuenta.Length == 0 || m.Cuenta.Length > 100)
            {
                return $"Falta la cuenta en el renglón {i}.";
            }

            if (m.Debe < 0 || m.Haber < 0 || (m.Debe == 0) == (m.Haber == 0))
            {
                return $"El renglón {i} lleva cargo o abono (uno de los dos, positivo).";
            }
        }

        var cargos = movimientos.Sum(m => m.Debe);
        var abonos = movimientos.Sum(m => m.Haber);
        return cargos == abonos ? null : $"No cuadra: cargos {cargos:N2} y abonos {abonos:N2} (diferencia {cargos - abonos:N2}).";
    }

    private static string Corto(string? texto, int max)
    {
        var t = (texto ?? "").Trim();
        return t.Length <= max ? t : t[..max];
    }

    private static PolizaManualDto Dto(PolizaManual p) => new()
    {
        Id = p.Id,
        Tipo = p.Tipo,
        Numero = p.Numero,
        Fecha = p.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        Concepto = p.Concepto,
        Movimientos = Movimientos(p).Select(m => new MovimientoManualDto { Cuenta = m.Cuenta, Nombre = m.Nombre, Texto = m.Texto, Debe = m.Debe, Haber = m.Haber }).ToList(),
    };

    public static List<MovimientoContable> Movimientos(PolizaManual p)
    {
        try
        {
            return JsonSerializer.Deserialize<List<MovimientoContable>>(p.Movimientos) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>La póliza a mano tal como la recibe el motor junto con las del mes.</summary>
    public static PolizaContable ParaElMotor(PolizaManual p) => new()
    {
        Operacion = "manual:" + p.Id,
        Tipo = p.Tipo,
        Numero = p.Numero,
        Fecha = p.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        Concepto = p.Concepto,
        Categoria = "manual",
        Movimientos = Movimientos(p),
    };

    public async Task<CatalogoContableDto> GetCatalogoAsync(Guid organizacionId)
    {
        await _autorizador.ExigirAsync(organizacionId, AccionEnOrganizacion.Ver);
        var r = new CatalogoContableDto();
        var perfil = await _perfiles.FirstOrDefaultAsync(p => p.OrganizacionId == organizacionId);
        r.InicioDeOperaciones = perfil?.Dato(CamposDelPerfil.FechaInicioDeOperaciones)?.Valor;

        // El más reciente es el que usa el motor para la contabilidad electrónica (MesaDeTrabajoAppService).
        var doc = (await _documentos.GetListAsync(d => d.OrganizacionId == organizacionId && d.Tipo == TipoDeDocumento.CatalogoDeCuentas))
            .OrderByDescending(d => d.CreationTime).FirstOrDefault();
        if (doc == null)
        {
            r.Avisos.Add("Todavía no hay catálogo propio: las pólizas usan el código agrupador del SAT. Sube el XML del catálogo (Anexo 24) para usar el tuyo.");
            return r;
        }

        r.Archivo = doc.NombreOriginal;
        r.SubidoUtc = doc.CreationTime;
        try
        {
            r.Cuentas = Leer(await _almacen.LeerAsync(doc));
        }
        catch (Exception ex) when (ex is XmlException or InvalidOperationException)
        {
            r.Avisos.Add("El archivo del catálogo no se pudo leer como XML del Anexo 24. Vuelve a subirlo.");
        }

        return r;
    }

    /// <summary>Las cuentas del XML del catálogo (Anexo 24: nodos «Ctas»), en el orden del archivo.</summary>
    public static List<CuentaDelCatalogoDto> Leer(byte[] xml)
    {
        var ajustes = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
        using var lector = XmlReader.Create(new MemoryStream(xml), ajustes);
        var x = XDocument.Load(lector);
        return x.Descendants().Where(e => e.Name.LocalName == "Ctas").Select(e => new CuentaDelCatalogoDto
        {
            NumCta = (string?)e.Attribute("NumCta") ?? "",
            Descripcion = (string?)e.Attribute("Desc") ?? "",
            CodAgrup = (string?)e.Attribute("CodAgrup") ?? "",
            SubCtaDe = string.IsNullOrWhiteSpace((string?)e.Attribute("SubCtaDe")) ? null : (string?)e.Attribute("SubCtaDe"),
            Nivel = int.TryParse((string?)e.Attribute("Nivel"), out var n) ? n : 1,
            Naturaleza = (string?)e.Attribute("Natur") ?? "",
        }).Where(c => c.NumCta.Length > 0).ToList();
    }

    // ---------- Inventario ----------

    public async Task<InventarioDto> GetInventarioAsync(Guid organizacionId, int anio, bool porClave)
    {
        await ExigirEquipoAsync(organizacionId, AccionEnOrganizacion.Ver);
        if (anio is < 2000 or > 2100)
        {
            throw new UserFriendlyException("Año fuera de rango.");
        }

        var r = new InventarioDto { Anio = anio };
        var perfil = await _perfiles.FirstOrDefaultAsync(p => p.OrganizacionId == organizacionId);
        var rfc = perfil?.Dato(CamposDelPerfil.Rfc)?.Valor?.Trim().ToUpperInvariant() ?? "";
        if (rfc.Length == 0)
        {
            r.Avisos.Add("Falta el RFC en el perfil fiscal: sin él no se sabe qué es compra y qué es venta.");
            return r;
        }

        await _lector.LeerPendientesAsync(organizacionId, 2000);
        var hasta = new DateOnly(anio, 12, 31);
        var docs = await _documentos.GetQueryableAsync();
        var q = from x in (await _renglones.GetQueryableAsync()).Where(x => x.OrganizacionId == organizacionId && (x.EmisorRfc == rfc || x.ReceptorRfc == rfc))
                join d in docs on x.DocumentoId equals d.Id
                where x.Fecha <= hasta && (x.TipoDeComprobante == "I" || x.TipoDeComprobante == "E")
                      && (d.EstatusSat == null || d.EstatusSat != "Cancelado")
                select new RenglonParaInventario(x.Fecha, x.TipoDeComprobante, x.EmisorRfc == rfc, x.ClaveProdServ, x.ClaveUnidad, x.Unidad,
                    x.Descripcion, x.Cantidad, x.Importe - x.Descuento, x.TipoDeCambio, x.Uuid, x.EmisorRfc == rfc ? x.ReceptorNombre : x.EmisorNombre);
        var filas = await _ejecutor.ToListAsync(q.Take(300_000));
        r.Productos = Kardex(filas, anio, porClave);
        if (r.Productos.Count == 0)
        {
            r.Avisos.Add("No hay productos (bienes) en las facturas hasta este año: solo servicios, o todavía no hay CFDI.");
        }

        if (r.Productos.Any(p => p.Negativo))
        {
            r.Avisos.Add("Algunos productos salen más de lo que entra: falta el inventario inicial, hay compras sin factura o la venta se describe distinto que la compra (prueba «Agrupar por clave del SAT»).");
        }

        return r;
    }

    public sealed record RenglonParaInventario(DateOnly Fecha, string Tipo, bool EsVenta, string ClaveProdServ, string ClaveUnidad, string Unidad,
        string Descripcion, decimal Cantidad, decimal ImporteNeto, decimal TipoDeCambio, string? Uuid, string Contraparte);

    /// <summary>¿Es un bien que se puede inventariar? Los servicios (segmentos 70 a 95 del catálogo del SAT, unidad E48 o ACT) no.</summary>
    public static bool EsBien(string clave, string claveUnidad)
    {
        if (claveUnidad is "E48" or "ACT" or "E51")
        {
            return false;
        }

        return clave.Length >= 2 && int.TryParse(clave[..2], out var seg) && seg < 70;
    }

    private static readonly Dictionary<string, string> Segmentos = new()
    {
        ["01"] = "Sin clave específica", ["10"] = "Material vivo animal y vegetal", ["11"] = "Minerales, textiles y vegetales no comestibles",
        ["12"] = "Químicos", ["13"] = "Resinas, caucho y elastómeros", ["14"] = "Papel", ["15"] = "Combustibles y lubricantes",
        ["20"] = "Maquinaria de minería y perforación", ["21"] = "Maquinaria agrícola", ["22"] = "Maquinaria de construcción",
        ["23"] = "Maquinaria industrial", ["24"] = "Manejo de materiales y empaques", ["25"] = "Vehículos y sus refacciones",
        ["26"] = "Equipo eléctrico de potencia", ["27"] = "Herramientas", ["30"] = "Materiales de construcción", ["31"] = "Componentes de fabricación",
        ["32"] = "Componentes electrónicos", ["39"] = "Material eléctrico e iluminación", ["40"] = "Distribución de fluidos y climatización",
        ["41"] = "Equipo de laboratorio y medición", ["42"] = "Equipo y material médico", ["43"] = "Tecnología y telecomunicaciones",
        ["44"] = "Artículos de oficina", ["45"] = "Imprenta, fotografía y audiovisual", ["46"] = "Seguridad y protección",
        ["47"] = "Limpieza", ["48"] = "Equipo para servicios (restaurantes, tiendas)", ["49"] = "Deportes y recreación",
        ["50"] = "Alimentos y bebidas", ["51"] = "Medicamentos", ["52"] = "Artículos domésticos", ["53"] = "Ropa, calzado y cuidado personal",
        ["54"] = "Relojes y joyería", ["55"] = "Publicaciones", ["56"] = "Muebles", ["60"] = "Instrumentos musicales, juegos y manualidades",
    };

    public static string Familia(string clave) =>
        clave.Length >= 2 && Segmentos.TryGetValue(clave[..2], out var f) ? f : "Otros bienes";

    private static string Llave(string texto)
    {
        var t = Regex.Replace(texto.ToLowerInvariant(), "[^a-z0-9áéíóúñü]+", " ").Trim();
        return t.Length > 80 ? t[..80] : t;
    }

    /// <summary>
    /// Kárdex a costo promedio: compras (I recibidas) entran al costo neto, ventas (I emitidas) salen al costo promedio,
    /// devoluciones (E) al revés. Lo anterior al año queda como existencia inicial.
    /// </summary>
    public static List<ProductoDeInventarioDto> Kardex(IEnumerable<RenglonParaInventario> filas, int anio, bool porClave)
    {
        var r = new List<ProductoDeInventarioDto>();
        var grupos = filas.Where(f => f.Cantidad > 0 && EsBien(f.ClaveProdServ, f.ClaveUnidad))
            .GroupBy(f => porClave ? f.ClaveProdServ : f.ClaveProdServ + "|" + Llave(f.Descripcion));
        foreach (var g in grupos)
        {
            var orden = g.OrderBy(f => f.Fecha).ThenBy(f => f.EsVenta).ToList();
            var primero = orden.FirstOrDefault(f => !f.EsVenta) ?? orden[0];
            var p = new ProductoDeInventarioDto
            {
                Clave = primero.ClaveProdServ,
                Descripcion = primero.Descripcion,
                Unidad = string.IsNullOrWhiteSpace(primero.Unidad) ? primero.ClaveUnidad : primero.Unidad,
                Familia = Familia(primero.ClaveProdServ),
            };
            decimal existencia = 0, saldo = 0, ultimoCosto = 0;
            var compras = false;
            var ventas = false;
            foreach (var f in orden)
            {
                if (f.Fecha.Year == anio && p.Kardex.Count == 0)
                {
                    p.ExistenciaInicial = existencia;
                    p.ValorInicial = Math.Round(saldo, 2);
                }

                var tc = f.TipoDeCambio > 0 ? f.TipoDeCambio : 1;
                var unitario = f.ImporteNeto * tc / f.Cantidad;
                var promedio = existencia > 0 ? saldo / existencia : ultimoCosto;
                string movimiento;
                decimal cantidad, costo;
                if (!f.EsVenta && f.Tipo == "I")
                {
                    compras = true;
                    movimiento = "Compra";
                    cantidad = f.Cantidad;
                    costo = unitario;
                    ultimoCosto = unitario;
                }
                else if (!f.EsVenta)
                {
                    movimiento = "Devolución a proveedor";
                    cantidad = -f.Cantidad;
                    costo = unitario;
                }
                else if (f.Tipo == "I")
                {
                    ventas = true;
                    movimiento = "Venta";
                    cantidad = -f.Cantidad;
                    costo = promedio;
                }
                else
                {
                    movimiento = "Devolución de cliente";
                    cantidad = f.Cantidad;
                    costo = promedio;
                }

                existencia += cantidad;
                saldo += cantidad * costo;
                if (existencia < 0)
                {
                    p.Negativo |= f.Fecha.Year == anio;
                }

                if (Math.Abs(existencia) < 0.000001m)
                {
                    existencia = 0;
                    saldo = 0;
                }

                if (f.Fecha.Year != anio)
                {
                    continue;
                }

                if (movimiento == "Venta")
                {
                    p.Salidas += f.Cantidad;
                    p.CostoDeVentas += f.Cantidad * costo;
                    p.ImporteVendido += f.ImporteNeto * tc;
                }
                else if (movimiento == "Devolución de cliente")
                {
                    p.Salidas -= f.Cantidad;
                    p.CostoDeVentas -= f.Cantidad * costo;
                    p.ImporteVendido -= f.ImporteNeto * tc;
                }
                else
                {
                    p.Entradas += cantidad;
                }

                if (p.Kardex.Count < 500)
                {
                    p.Kardex.Add(new RenglonDeKardexDto
                    {
                        Fecha = f.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        Movimiento = movimiento,
                        Uuid = f.Uuid,
                        Contraparte = f.Contraparte,
                        Cantidad = cantidad,
                        CostoUnitario = Math.Round(costo, 4),
                        Existencia = existencia,
                        Saldo = Math.Round(saldo, 2),
                    });
                }
            }

            if (p.Kardex.Count == 0)
            {
                p.ExistenciaInicial = existencia;
                p.ValorInicial = Math.Round(saldo, 2);
            }

            if (p.Kardex.Count == 0 && existencia == 0)
            {
                continue;
            }

            p.ExistenciaFinal = existencia;
            p.ValorFinal = Math.Round(saldo, 2);
            p.CostoPromedio = existencia > 0 ? Math.Round(saldo / existencia, 4) : Math.Round(ultimoCosto, 4);
            p.CostoDeVentas = Math.Round(p.CostoDeVentas, 2);
            p.ImporteVendido = Math.Round(p.ImporteVendido, 2);
            p.Clase = compras && ventas ? "Mercancía" : ventas ? "Solo ventas" : "Consumo o insumo";
            r.Add(p);
        }

        return r.OrderBy(p => p.Familia).ThenBy(p => p.Descripcion).ToList();
    }
}
