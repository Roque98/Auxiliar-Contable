using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using AuxiliarContable.Boveda;
using AuxiliarContable.Contabilidad;
using AuxiliarContable.Documentos;
using AuxiliarContable.MotorFiscal;
using AuxiliarContable.Organizaciones;
using AuxiliarContable.PerfilesFiscales;
using Shouldly;
using Volo.Abp.Authorization;
using Volo.Abp.Content;
using Xunit;

namespace AuxiliarContable;

/// <summary>
/// Contabilidad al día: lo que entra o cambia en un mes lo deja «por actualizar» y, después de un momento sin cambios,
/// se concilia el banco (si sus archivos cambiaron), se amarra lo seguro sin Claude y se rehacen las pólizas con lo
/// capturado para el cierre. Lo que cambia la propia actualización no la vuelve a pedir.
/// </summary>
public class ContabilidadAlDiaIntegrationTests : ConJerarquiaTestBase
{
    private const string Rfc = "GODE561231GR8";
    private const string Uuid = "6F9619FF-8B86-D011-B42D-00C04FC964A1";

    private readonly IMesaDeTrabajoAppService _mesa;
    private readonly ContabilidadAlDia _alDia;
    private readonly MotorFiscalDePrueba _motor;
    private Guid _cliente;

    private static DateTime Dia => new(DateTime.Now.Year, DateTime.Now.Month, 1);

    public ContabilidadAlDiaIntegrationTests(PostgresFixture fixture) : base(fixture)
    {
        _mesa = GetRequiredService<IMesaDeTrabajoAppService>();
        _alDia = GetRequiredService<ContabilidadAlDia>();
        _motor = (MotorFiscalDePrueba)GetRequiredService<IMotorFiscal>();
    }

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _motor.Reiniciar();
        _cliente = await ClienteAsync("Constructora Lupita", Rfc);
    }

    private async Task<Guid> ClienteAsync(string nombre, string? rfc)
    {
        var cliente = await CrearOrganizacionAsync(nombre);
        await WithUnitOfWorkAsync(() => GetRequiredService<MembresiasDeOrganizacion>().AgregarAsync(cliente, Usuario.Id, RolEnOrganizacion.Miembro));
        if (rfc != null)
        {
            await ComoAsync(Administrador, () => GetRequiredService<IPerfilFiscalAppService>().ResponderAsync(cliente,
                new ResponderDatoDelPerfilDto { Campo = CamposDelPerfil.Rfc, Valor = rfc }));
        }

        return cliente;
    }

    private static string Xml(string uuid, decimal total) =>
        $"""<?xml version="1.0" encoding="UTF-8"?><cfdi:Comprobante xmlns:cfdi="http://www.sat.gob.mx/cfd/4" xmlns:tfd="http://www.sat.gob.mx/TimbreFiscalDigital" Version="4.0" Fecha="{Dia:yyyy-MM-dd}T10:00:00" Total="{total:0.00}" TipoDeComprobante="I"><cfdi:Emisor Rfc="AAA010101AAA" Nombre="MATERIALES DEL BAJIO"/><cfdi:Receptor Rfc="{Rfc}" Nombre="CONSTRUCTORA"/><cfdi:Conceptos><cfdi:Concepto Descripcion="Mortero 50 kg"/></cfdi:Conceptos><cfdi:Complemento><tfd:TimbreFiscalDigital UUID="{uuid}"/></cfdi:Complemento></cfdi:Comprobante>""";

    private Task SubirAsync(string nombre, TipoDeDocumento tipo, string contenido, Guid? cliente = null) =>
        ComoAsync(Usuario, () => GetRequiredService<IBovedaAppService>().SubirAsync(cliente ?? _cliente, tipo,
            new RemoteStreamContent(new MemoryStream(Encoding.UTF8.GetBytes(contenido)), nombre, "application/octet-stream"),
            Dia.Year, Dia.Month));

    private Task<ContabilidadAlDiaDto> VerAsync(Guid? cliente = null) =>
        ComoAsync(Administrador, () => _mesa.GetContabilidadAlDiaAsync(cliente ?? _cliente, Dia.Year, Dia.Month));

    private Task<int> ActualizarAsync() => _alDia.ActualizarAsync(maximo: 500, espera: TimeSpan.Zero);

    [Fact]
    public async Task Lo_que_entra_concilia_amarra_y_rehace_las_polizas_solo()
    {
        // El cliente no ve la contabilidad al día.
        await Should.ThrowAsync<AbpAuthorizationException>(() => ComoAsync(Usuario, () => _mesa.GetContabilidadAlDiaAsync(_cliente, Dia.Year, Dia.Month)));

        _motor.Conciliacion = new ResultadoDeConciliacion
        {
            Cuentas = [new CuentaLeida { Banco = "BANORTE", Cuenta = "0123", Cuadra = true }],
            Movimientos =
            [
                new MovimientoLeido { Fecha = Dia.AddDays(4).ToString("dd/MM/yyyy"), Concepto = "SPEI MATERIALES", Naturaleza = "cargo", Importe = 1160m,
                    Cuenta = "0123", Conciliacion = new ConciliacionDeMovimiento { Estado = "conciliado", Facturas = [Uuid] } },
            ],
        };
        _motor.Contabilidad = (_, ops, _) => new ResultadoContable
        {
            Polizas = [.. ops.Select((o, i) => new PolizaContable { Operacion = o.Id, Tipo = "Egresos", Numero = i + 1 })],
        };

        await SubirAsync("mortero.xml", TipoDeDocumento.Cfdi, Xml(Uuid, 1160m));
        await SubirAsync("banorte.pdf", TipoDeDocumento.EstadoDeCuenta, "%PDF-1.4 estado");
        var antes = await VerAsync();
        antes.Actualizando.ShouldBeTrue();
        (antes.SeActualizaUtc!.Value - DateTime.UtcNow).ShouldBeGreaterThan(TimeSpan.FromMinutes(8));
        (await _alDia.ActualizarAsync(maximo: 500)).ShouldBe(0); // con la espera normal todavía no

        (await ActualizarAsync()).ShouldBe(1);
        var hecho = await VerAsync();
        hecho.Actualizando.ShouldBeFalse();
        hecho.Error.ShouldBeNull();
        hecho.Resumen.ShouldBe("Se concilió el banco · 1 movimiento del banco amarrado · 1 póliza.");
        _motor.EstadosRecibidos.ShouldBe(["banorte.pdf"]);
        _motor.PeticionesDeAmarre.ShouldBe(0); // sin Claude

        // La factura y su pago del banco quedaron en una sola operación, y esa se contabilizó.
        var mandada = _motor.Contabilizadas.ShouldHaveSingleItem();
        mandada.Factura.Uuid.ShouldBe(Uuid);
        mandada.Transaccion.Importe.ShouldBe(1160m);
        (await ComoAsync(Administrador, () => _mesa.GetPolizasAsync(_cliente, Dia.Year, Dia.Month)))!.Resultado.Polizas.Count.ShouldBe(1);

        // Lo que cambió la actualización (la conciliación, la operación del banco) no la vuelve a pedir.
        (await VerAsync()).Actualizando.ShouldBeFalse();
        (await ActualizarAsync()).ShouldBe(0);

        // Llega otra factura: se vuelve a conciliar (cambiaron los archivos del mes) y a contabilizar.
        await SubirAsync("arena.xml", TipoDeDocumento.Cfdi, Xml("6F9619FF-8B86-D011-B42D-00C04FC964A2", 500m));
        (await VerAsync()).Actualizando.ShouldBeTrue();
        (await ActualizarAsync()).ShouldBe(1);
        _motor.EstadosRecibidos.Count.ShouldBe(2);
        _motor.Contabilizadas.Count.ShouldBe(2);
        (await VerAsync()).Resumen.ShouldBe("Se concilió el banco · 2 pólizas.");
    }

    [Fact]
    public async Task El_vistazo_rapido_resume_lo_que_tiene_y_debe_y_solo_deja_elegir_del_catalogo()
    {
        _motor.Contabilidad = (_, ops, _) => new ResultadoContable
        {
            Polizas =
            [
                .. ops.Select((o, i) => new PolizaContable
                {
                    Operacion = o.Id, Tipo = "Diario", Numero = i + 1, Fecha = Dia.AddDays(4).ToString("yyyy-MM-dd"), Concepto = "Mortero a crédito",
                    Movimientos =
                    [
                        new MovimientoContable { Cuenta = "115.01", Nombre = "Inventario", Debe = 1000m },
                        new MovimientoContable { Cuenta = "119.01", Nombre = "IVA pendiente de pago", Debe = 160m },
                        new MovimientoContable { Cuenta = "201.01", Nombre = "Proveedores nacionales", Haber = 1160m },
                    ],
                }),
            ],
        };
        await SubirAsync("mortero.xml", TipoDeDocumento.Cfdi, Xml(Uuid, 1160m));
        await ComoAsync(Administrador, () => _mesa.GenerarPolizasAsync(_cliente, Dia.Year, Dia.Month, new DatosDeCierre()));

        var vistazos = GetRequiredService<Concentrado.IVistazosAppService>();
        var v = await ComoAsync(Usuario, () => vistazos.GetAsync(_cliente, Dia.Year, Dia.Month));
        (v.PorOmision, v.LoQueTienes, v.LoQueDebes).ShouldBe((true, 1160m, 1160m));
        var proveedores = v.Vistazos.Single(x => x.Clave == "proveedores");
        (proveedores.Saldo, proveedores.SaldoAnterior, proveedores.Aumentos).ShouldBe((1160m, 0m, 1160m));

        // Elige del catálogo (un tema o una cuenta), quita, y lo que no está en el catálogo no se puede
        v = await ComoAsync(Usuario, () => vistazos.AgregarAsync(_cliente, Dia.Year, Dia.Month, "cuenta:115.01"));
        v.PorOmision.ShouldBeFalse();
        v.Vistazos.Single(x => x.Clave == "cuenta:115.01").Saldo.ShouldBe(1000m);
        v = await ComoAsync(Usuario, () => vistazos.QuitarAsync(_cliente, Dia.Year, Dia.Month, "dinero"));
        v.Vistazos.ShouldNotContain(x => x.Clave == "dinero");
        await Should.ThrowAsync<Volo.Abp.UserFriendlyException>(() => ComoAsync(Usuario, () => vistazos.AgregarAsync(_cliente, Dia.Year, Dia.Month, "mi-tema-inventado")));
        (await ComoAsync(Usuario, () => vistazos.GetCatalogoAsync())).ShouldContain(g => g.Grupo == "Lo que debes" && g.Vistazos.Any(x => x.Clave == "acreedores"));
    }

    [Fact]
    public async Task El_respaldo_del_mes_sale_en_excel_formulado_y_solo_para_el_despacho()
    {
        _motor.Contabilidad = (_, ops, _) => new ResultadoContable
        {
            Polizas =
            [
                .. ops.Select((o, i) => new PolizaContable
                {
                    Operacion = o.Id, Tipo = "Egresos", Numero = i + 1, Fecha = Dia.AddDays(4).ToString("yyyy-MM-dd"), Concepto = "Mortero",
                    Movimientos =
                    [
                        new MovimientoContable { Cuenta = "115.01", Nombre = "Inventario", Debe = 1000m },
                        new MovimientoContable { Cuenta = "118.01", Nombre = "IVA acreditable pagado", Debe = 160m },
                        new MovimientoContable { Cuenta = "102.01", Nombre = "Bancos nacionales", Haber = 1160m },
                    ],
                }),
            ],
        };
        await SubirAsync("mortero.xml", TipoDeDocumento.Cfdi, Xml(Uuid, 1160m));
        await ComoAsync(Administrador, () => _mesa.GenerarPolizasAsync(_cliente, Dia.Year, Dia.Month, new DatosDeCierre()));

        var respaldo = GetRequiredService<IRespaldoDelMesAppService>();
        await Should.ThrowAsync<AbpAuthorizationException>(() => ComoAsync(Usuario, () => respaldo.GetExcelAsync(_cliente, Dia.Year, Dia.Month)));
        var archivo = await ComoAsync(Administrador, () => respaldo.GetExcelAsync(_cliente, Dia.Year, Dia.Month));
        archivo.FileName.ShouldEndWith(".xlsx");
        using var libro = new ClosedXML.Excel.XLWorkbook(archivo.GetStream());
        libro.Worksheets.Select(h => h.Name).ShouldContain("Estados financieros");
        libro.RecalculateAllFormulas();
        var balanza = libro.Worksheet("Balanza");
        balanza.RowsUsed().First(r => r.Cell(1).GetString() == "115.01").Cell(7).GetDouble().ShouldBe(1000);
        libro.Worksheets.SelectMany(h => h.CellsUsed(c => c.GetString() == "NO CUADRA")).ShouldBeEmpty();

        // Todo junto en un .zip, con su LEEME
        var paquete = await ComoAsync(Administrador, () => respaldo.GetPaqueteAsync(_cliente, Dia.Year, Dia.Month));
        paquete.FileName.ShouldEndWith(".zip");
        using var zip = new System.IO.Compression.ZipArchive(paquete.GetStream());
        zip.Entries.Select(e => e.FullName).ShouldContain("LEEME.txt");
        zip.Entries.ShouldContain(e => e.FullName.EndsWith(".xlsx"));
        await Should.ThrowAsync<AbpAuthorizationException>(() => ComoAsync(Usuario, () => respaldo.GetPaqueteAsync(_cliente, Dia.Year, Dia.Month)));
    }

    [Fact]
    public async Task Conserva_lo_capturado_para_el_cierre_y_actualizar_ahora_no_espera()
    {
        await SubirAsync("mortero.xml", TipoDeDocumento.Cfdi, Xml(Uuid, 1160m));
        await ComoAsync(Administrador, () => _mesa.GenerarPolizasAsync(_cliente, Dia.Year, Dia.Month,
            new DatosDeCierre { InventarioInicial = 5000m, InventarioFinal = 4500m }));
        _motor.Reiniciar();

        // Sin estados de cuenta no se concilia nada; las pólizas se rehacen con el inventario que se capturó.
        await ComoAsync(Administrador, () => _mesa.ActualizarContabilidadAsync(_cliente, Dia.Year, Dia.Month));
        (await VerAsync()).Actualizando.ShouldBeTrue();
        (await _alDia.ActualizarAsync(maximo: 500)).ShouldBe(1);
        _motor.CierreRecibido.ShouldNotBeNull().InventarioFinal.ShouldBe(4500m);
        _motor.EstadosRecibidos.ShouldBeEmpty();
        var visto = await VerAsync();
        visto.Actualizando.ShouldBeFalse();
        visto.Resumen.ShouldBe("0 pólizas.");
        (await ComoAsync(Administrador, () => _mesa.GetPolizasAsync(_cliente, Dia.Year, Dia.Month)))!.Cierre!.InventarioFinal.ShouldBe(4500m);

        // El cliente no la pide.
        await Should.ThrowAsync<AbpAuthorizationException>(() => ComoAsync(Usuario, () => _mesa.ActualizarContabilidadAsync(_cliente, Dia.Year, Dia.Month)));
    }

    [Fact]
    public async Task Sin_rfc_se_detiene_y_si_el_motor_falla_se_reintenta()
    {
        var sinRfc = await ClienteAsync("Sin RFC", null);
        await SubirAsync("mortero.xml", TipoDeDocumento.Cfdi, Xml(Uuid, 1160m), sinRfc);
        (await ActualizarAsync()).ShouldBe(0);
        var detenida = await VerAsync(sinRfc);
        detenida.Actualizando.ShouldBeFalse(); // no se reintenta sola hasta que cambie algo
        detenida.Error.ShouldNotBeNull().ShouldContain("RFC");

        await SubirAsync("mortero.xml", TipoDeDocumento.Cfdi, Xml("6F9619FF-8B86-D011-B42D-00C04FC964A3", 1160m));
        _motor.Caido = true;
        (await ActualizarAsync()).ShouldBe(0);
        var caida = await VerAsync();
        caida.Actualizando.ShouldBeTrue();
        caida.Error.ShouldNotBeNullOrWhiteSpace();

        _motor.Caido = false;
        (await ActualizarAsync()).ShouldBe(1);
        var bien = await VerAsync();
        bien.Actualizando.ShouldBeFalse();
        bien.Error.ShouldBeNull();
    }
}
