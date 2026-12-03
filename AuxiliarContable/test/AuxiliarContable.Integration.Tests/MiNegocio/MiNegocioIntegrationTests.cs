using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using AuxiliarContable.Boveda;
using AuxiliarContable.Contabilidad;
using AuxiliarContable.Documentos;
using AuxiliarContable.PerfilesFiscales;
using AuxiliarContable.MiNegocio;
using AuxiliarContable.MotorFiscal;
using AuxiliarContable.Organizaciones;
using Shouldly;
using Volo.Abp.Content;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Guids;
using Xunit;

namespace AuxiliarContable;

/// <summary>
/// «Mi negocio»: el balance general (Activo = Pasivo + Capital) y la ficha de cada proveedor, de las pólizas del
/// cliente. Lo ve quien pertenece al cliente; lo ajeno no existe (404). Datos inventados.
/// </summary>
public class MiNegocioIntegrationTests : ConJerarquiaTestBase
{
    private const string Proveedor = "AAA010101AAA";

    private readonly IMiNegocioAppService _negocio;
    private Guid _cliente;

    private static DateTime Dia => new(DateTime.Now.Year, DateTime.Now.Month, 1);
    private static string Periodo => $"{Dia:yyyy-MM}";

    public MiNegocioIntegrationTests(PostgresFixture fixture) : base(fixture)
    {
        _negocio = GetRequiredService<IMiNegocioAppService>();
    }

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _cliente = await CrearOrganizacionAsync("Tienda Mi Negocio");
        await WithUnitOfWorkAsync(() => GetRequiredService<MembresiasDeOrganizacion>().AgregarAsync(_cliente, Usuario.Id, RolEnOrganizacion.Miembro));
        await WithUnitOfWorkAsync(async () =>
        {
            var guids = GetRequiredService<IGuidGenerator>();
            var apertura = new SaldosDeApertura(guids.Create(), _cliente);
            apertura.Poner(Dia.Year, 1, JsonSerializer.Serialize(new List<SaldoDeApertura>
            {
                new() { Cuenta = "102.01", Deudor = 50000 }, new() { Cuenta = "301.01", Acreedor = 50000 },
            }));
            await GetRequiredService<IRepository<SaldosDeApertura, Guid>>().InsertAsync(apertura);
            var mes = new PolizasDelMes(guids.Create(), _cliente, Dia.Year, Dia.Month);
            mes.Guardar(JsonSerializer.Serialize(new ResultadoContable
            {
                Polizas =
                [
                    new PolizaContable
                    {
                        Tipo = "Diario", Numero = 1, Fecha = $"{Periodo}-02", Concepto = "Mayorista de prueba · mercancía", Rfc = Proveedor,
                        Movimientos =
                        [
                            new MovimientoContable { Cuenta = "115.01", Debe = 10000 }, new MovimientoContable { Cuenta = "118.01", Debe = 1600 },
                            new MovimientoContable { Cuenta = "201.01", Haber = 11600 },
                        ],
                    },
                    new PolizaContable
                    {
                        Tipo = "Egresos", Numero = 2, Fecha = $"{Periodo}-12", Concepto = "Pago · Mayorista de prueba · transferencia", Rfc = Proveedor,
                        Movimientos = [new MovimientoContable { Cuenta = "201.01", Debe = 5800 }, new MovimientoContable { Cuenta = "102.01", Haber = 5800 }],
                    },
                    new PolizaContable
                    {
                        Tipo = "Ingresos", Numero = 3, Fecha = $"{Periodo}-15", Concepto = "Cliente de prueba · venta", Rfc = "BBB010101BBB",
                        Movimientos =
                        [
                            new MovimientoContable { Cuenta = "102.01", Debe = 23200 }, new MovimientoContable { Cuenta = "401.01", Haber = 20000 },
                            new MovimientoContable { Cuenta = "208.01", Haber = 3200 },
                        ],
                    },
                ],
            }), DateTime.UtcNow, null);
            await GetRequiredService<IRepository<PolizasDelMes, Guid>>().InsertAsync(mes);
        });
    }

    [Fact]
    public async Task El_estado_de_resultados_sigue_la_B3_y_cuadra_con_el_balance()
    {
        var e = await ComoAsync(Usuario, () => _negocio.GetResultadosAsync(_cliente, Dia.Year, Dia.Month));
        e.HayContabilidad.ShouldBeTrue();
        // Vendió 20,000 sin costo ni gastos registrados: la utilidad neta es el resultado del ejercicio del balance
        (e.VentasNetas, e.UtilidadBruta, e.UtilidadNeta, e.UtilidadNetaDelMes, e.MargenNeto).ShouldBe((20000m, 20000m, 20000m, 20000m, (decimal?)100m));
        e.Renglones.Select(r => r.Clave).ShouldBe(["ingresos", "costo", "bruta", "gastos", "operacion", "rif", "antes", "impuestos", "neta", "integral"]);
        var ventas = e.Renglones[0];
        var norma = ventas.Normas.ShouldHaveSingleItem();
        (norma.Clave, norma.Saldo).ShouldBe(("D-1", 20000m));
        norma.Rubros.ShouldHaveSingleItem().Cuentas.ShouldHaveSingleItem().Clave.ShouldBe("401.01");
        e.Avisos.ShouldContain(a => a.Contains("No hay costo de ventas"));
        e.Avisos.ShouldContain(a => a.Contains("impuestos a la utilidad"));
        e.Fichas.Keys.ShouldContain("B-3");
        e.Fichas.Keys.ShouldContain("D-1");
        e.Catalogo.ShouldBe("sat");

        var b = await ComoAsync(Usuario, () => _negocio.GetBalanceAsync(_cliente, Dia.Year, Dia.Month));
        b.Secciones.Single(s => s.Clave == "capital").Rubros.Single(r => r.Clave == "resultado_del_ejercicio").Saldo.ShouldBe(e.UtilidadNeta);
    }

    [Fact]
    public async Task El_flujo_de_efectivo_sigue_la_B2_y_llega_al_saldo_de_bancos()
    {
        var f = await ComoAsync(Usuario, () => _negocio.GetFlujosAsync(_cliente, Dia.Year, Dia.Month));
        // Banco: 50,000 de apertura + 23,200 cobrados − 5,800 pagados = 67,400 (lo mismo que el balance)
        (f.EfectivoAlInicio, f.Operacion, f.Inversion, f.Financiamiento, f.IncrementoNeto, f.EfectivoAlFinal).ShouldBe((50000m, 17400m, 0m, 0m, 17400m, 67400m));
        f.IncrementoDelMes.ShouldBe(17400m);
        var operacion = f.Actividades.Single(a => a.Clave == "operacion");
        operacion.Conceptos.Select(c => (c.Nombre, c.Importe)).ShouldBe([("Cobros a clientes", 23200m), ("Pagos a proveedores de bienes y servicios", -5800m)]);
        operacion.Conceptos[0].Polizas.ShouldHaveSingleItem().Poliza.ShouldBe("Ingresos 3");
        // Indirecto: utilidad antes de impuestos 20,000 y los cambios en el capital de trabajo llegan a la misma operación
        f.Indirecto[0].Importe.ShouldBe(20000m);
        f.Indirecto.Sum(r => r.Importe).ShouldBe(17400m);
        f.Fichas.Keys.ShouldContain("B-2");
        f.Avisos.ShouldNotContain(a => a.Contains("no cuadra"));
    }

    [Fact]
    public async Task El_capital_sigue_la_B4_y_llega_al_del_balance()
    {
        var c = await ComoAsync(Usuario, () => _negocio.GetCapitalAsync(_cliente, Dia.Year, Dia.Month));
        // Capital social de apertura 50,000 + utilidad 20,000 = 70,000 (el capital del balance)
        (c.CapitalAlInicio, c.MovimientosDePropietarios, c.ResultadoIntegral, c.CapitalAlFinal, c.CapitalDelBalance).ShouldBe((50000m, 0m, 20000m, 70000m, 70000m));
        c.Columnas.Select(x => x.Clave).ShouldBe(["capital_social", "resultados"]);
        c.Renglones.Select(r => r.Clave).ShouldBe(["inicial", "utilidad", "resultado_integral", "final"]);
        c.Renglones.Single(r => r.Clave == "final").Importes.ShouldBe([50000m, 20000m]);
        c.Fichas.Keys.ShouldContain("B-4");
        c.Avisos.ShouldNotContain(a => a.Contains("no cuadran"));
    }

    [Fact]
    public async Task Comparativo_contra_la_apertura_y_notas_con_la_integracion()
    {
        // Sin contabilidad del año anterior, el balance se compara con los saldos de apertura de enero
        var b = await ComoAsync(Usuario, () => _negocio.GetBalanceAsync(_cliente, Dia.Year, Dia.Month));
        (b.HayAnterior, b.ActivoAnterior, b.PasivoAnterior, b.CapitalAnterior).ShouldBe((true, (decimal?)50000m, (decimal?)0m, (decimal?)50000m));
        b.Anterior.ShouldStartWith("los saldos de apertura");
        var c1 = b.Secciones.Single(s => s.Clave == "activo").Grupos.Single(g => g.Nombre == "Activo a corto plazo").Normas.Single(n => n.Clave == "C-1");
        (c1.Saldo, c1.SaldoAnterior).ShouldBe((67400m, (decimal?)50000m));
        var e = await ComoAsync(Usuario, () => _negocio.GetResultadosAsync(_cliente, Dia.Year, Dia.Month));
        e.HayAnterior.ShouldBeFalse();                          // no hay resultados del año anterior

        var n = await ComoAsync(Usuario, () => _negocio.GetNotasAsync(_cliente, Dia.Year, Dia.Month));
        n.Notas.First().Titulo.ShouldBe("Actividad de la entidad y bases de preparación");
        n.Notas.Select(x => x.Numero).ShouldBe(Enumerable.Range(1, n.Notas.Count));
        var efectivo = n.Notas.Single(x => x.Tabla.Count > 0 && x.Normas.Split(", ")[0] == "C-1");
        efectivo.Tabla.Last().ShouldSatisfyAllConditions(t => t.Total.ShouldBeTrue(), t => t.Actual.ShouldBe(67400m), t => t.Anterior.ShouldBe(50000m));
        n.Notas.Single(x => x.Titulo == "Capital contable").Tabla.Last().Actual.ShouldBe(70000m);
        n.Notas.Single(x => x.Titulo == "Principales políticas contables").PorCompletar.ShouldContain(p => p.Pregunta.Contains("C-4"));
        n.PorRevisar.ShouldNotBeEmpty();

        // Lo que escribe el despacho se guarda por ejercicio y se arrastra al siguiente
        await ComoAsync(Usuario, () => _negocio.GuardarTextoDeNotaAsync(_cliente, new TextoDeNotaDto { Anio = Dia.Year, Clave = "actividad", Texto = "  Comercio de abarrotes. " }));
        await ComoAsync(Usuario, () => _negocio.GuardarTextoDeNotaAsync(_cliente, new TextoDeNotaDto { Anio = Dia.Year, Clave = "autorizacion", Texto = "Por el administrador." }));
        var conTexto = await ComoAsync(Usuario, () => _negocio.GetNotasAsync(_cliente, Dia.Year, Dia.Month));
        conTexto.Notas[0].PorCompletar.Single(p => p.Clave == "actividad").Texto.ShouldBe("Comercio de abarrotes.");
        conTexto.Faltan.ShouldBe(n.Faltan - 2);
        var siguiente = await ComoAsync(Usuario, () => _negocio.GetNotasAsync(_cliente, Dia.Year + 1, 1));
        siguiente.Notas[0].PorCompletar.Single(p => p.Clave == "actividad").DeAnio.ShouldBe(Dia.Year);
        siguiente.Notas[0].PorCompletar.Single(p => p.Clave == "autorizacion").Texto.ShouldBeNull();
        await ComoAsync(Usuario, () => _negocio.GuardarTextoDeNotaAsync(_cliente, new TextoDeNotaDto { Anio = Dia.Year, Clave = "actividad", Texto = "" }));
        (await ComoAsync(Usuario, () => _negocio.GetNotasAsync(_cliente, Dia.Year, Dia.Month))).Faltan.ShouldBe(n.Faltan - 1);
        await Should.ThrowAsync<Volo.Abp.UserFriendlyException>(() => ComoAsync(Usuario, () => _negocio.GuardarTextoDeNotaAsync(_cliente, new TextoDeNotaDto { Anio = Dia.Year, Clave = "no vale!", Texto = "x" })));

        // El estado de actividades (NIF B-16): sin ser no lucrativa lo avisa; con las restricciones declaradas, todo cuadra con el balance
        await ComoAsync(Usuario, () => _negocio.GuardarRestriccionesAsync(_cliente, new RestriccionesDelPatrimonioDto { Temporales = ["302.04"], DeProgramas = ["601"] }));
        var act = await ComoAsync(Usuario, () => _negocio.GetActividadesAsync(_cliente, Dia.Year, Dia.Month));
        act.EsNoLucrativa.ShouldBeFalse();
        act.Restricciones.Temporales.ShouldBe(["302.04"]);
        act.Secciones.Select(s => s.Clave).ShouldBe([EstadoDeActividades.NoRestringido, EstadoDeActividades.Temporal, EstadoDeActividades.Permanente]);
        act.PatrimonioAlFinal.ShouldBe(act.PatrimonioDelBalance);
        act.PatrimonioAlFinal.ShouldBe(70000m);

        // El paquete para entregar, en PDF y en Word
        var pdf = await ComoAsync(Usuario, () => _negocio.GetPaqueteAsync(_cliente, Dia.Year, Dia.Month, "pdf"));
        (pdf.ContentType, pdf.FileName!.EndsWith(".pdf")).ShouldBe(("application/pdf", true));
        pdf.ContentLength.ShouldNotBeNull().ShouldBeGreaterThan(1000);
        (await ComoAsync(Usuario, () => _negocio.GetPaqueteAsync(_cliente, Dia.Year, Dia.Month, "word"))).FileName!.ShouldEndWith(".docx");
        await Should.ThrowAsync<Volo.Abp.UserFriendlyException>(() => ComoAsync(Usuario, () => _negocio.GetPaqueteAsync(_cliente, Dia.Year, Dia.Month, "excel")));
    }

    [Fact]
    public async Task El_balance_cuadra_y_el_proveedor_tiene_su_ficha()
    {
        var b = await ComoAsync(Usuario, () => _negocio.GetBalanceAsync(_cliente, Dia.Year, Dia.Month));
        b.HayContabilidad.ShouldBeTrue();
        // Activo: banco 50,000 − 5,800 + 23,200 = 67,400; inventario 10,000; IVA acreditable pendiente 1,600
        b.Activo.ShouldBe(79000m);
        // Pasivo: proveedor 5,800 + IVA trasladado 3,200; capital: 50,000 + resultado 20,000
        b.Pasivo.ShouldBe(9000m);
        b.Capital.ShouldBe(70000m);
        b.Diferencia.ShouldBe(0m);
        b.Secciones.Single(s => s.Clave == "capital").Rubros.ShouldContain(r => r.Clave == "resultado_del_ejercicio" && r.Saldo == 20000m);

        // El árbol por NIF: activo a corto plazo (B-6) -> C-1 efectivo, C-3 cuentas por cobrar (IVA acreditable), C-4 inventarios
        var corto = b.Secciones.Single(s => s.Clave == "activo").Grupos.Where(g => g.Total != 0).ShouldHaveSingleItem();
        corto.Nombre.ShouldBe("Activo a corto plazo");
        corto.Normas.Where(n => n.Saldo != 0).Select(n => (n.Clave, n.Saldo)).ShouldBe([("C-1", 67400m), ("C-3", 1600m), ("C-4", 10000m)]);
        b.Secciones.Single(s => s.Clave == "pasivo").Grupos.Single(g => g.Total != 0).Normas.Where(n => n.Saldo != 0).ShouldHaveSingleItem().Clave.ShouldBe("C-19");

        // Aunque estén en cero, se ve toda la estructura: el activo a largo plazo con su C-6 y sus rubros
        var largo = b.Secciones.Single(s => s.Clave == "activo").Grupos.Single(g => g.Nombre == "Activo a largo plazo");
        largo.Normas.Single(n => n.Clave == "C-6").Rubros.ShouldContain(r => r.Clave == "156" && r.Saldo == 0 && r.Cuentas.Count == 0);
        b.Secciones.Single(s => s.Clave == "activo").Total.ShouldBe(79000m);
        b.Secciones.Single(s => s.Clave == "capital").Grupos.SelectMany(g => g.Normas).ShouldContain(n => n.Clave == "C-11");
        b.Catalogo.ShouldBe("sat");                              // no subió catálogo propio

        var lista = await ComoAsync(Usuario, () => _negocio.GetProveedoresAsync(_cliente, Dia.Year, Dia.Month));
        var p = lista.Proveedores.First();
        (p.Rfc, p.Nombre, p.ComprasDelAnio, p.Saldo, p.Tipo, p.DiasPromedioDePago).ShouldBe((Proveedor, "Mayorista de prueba", 10000m, 5800m, "insumo", (int?)10));
        p.Concentracion.ShouldBe(100m);
        p.Clase.ShouldBe("A");
        (lista.Dependencia!.Hhi, lista.Dependencia.Nivel, lista.Dependencia.Principal, lista.Dependencia.PrincipalNombre)
            .ShouldBe((10000m, "alta", 100m, "Mayorista de prueba"));
        lista.Avisos.ShouldContain(a => a.Contains("proveedor alterno"));

        var ficha = await ComoAsync(Usuario, () => _negocio.GetProveedorAsync(_cliente, Dia.Year, Dia.Month, Proveedor.ToLowerInvariant()));
        ficha.Lugar.ShouldBe(1);
        ficha.Antiguedad.Sum(t => t.Importe).ShouldBe(5800m);
        ficha.Operaciones.Select(o => o.Tipo).ShouldBe(["pago", "compra"]);
        ficha.Clasificacion.ShouldHaveSingleItem().Cuentas.ShouldHaveSingleItem().ShouldStartWith("115.01");
        lista.Proveedores.ShouldNotContain(x => x.Rfc == "BBB010101BBB");     // el cliente no es proveedor

        var clientes = await ComoAsync(Usuario, () => _negocio.GetClientesAsync(_cliente, Dia.Year, Dia.Month));
        var c = clientes.Clientes.ShouldHaveSingleItem();
        (c.Rfc, c.Nombre, c.VentasDelAnio, c.Saldo, c.PorcentajeACredito, c.Concentracion).ShouldBe(("BBB010101BBB", "Cliente de prueba", 20000m, 0m, 0m, 100m));
        (c.Clase, clientes.Dependencia!.Hhi, clientes.Dependencia.PublicoEnGeneral).ShouldBe(("A", 10000m, 0m));
        var fichaCliente = await ComoAsync(Usuario, () => _negocio.GetClienteAsync(_cliente, Dia.Year, Dia.Month, "BBB010101BBB"));
        fichaCliente.Operaciones.ShouldHaveSingleItem().Tipo.ShouldBe("venta");

        var bancos = await ComoAsync(Usuario, () => _negocio.GetBancosAsync(_cliente, Dia.Year, Dia.Month));
        (bancos.Saldo, bancos.SaldoBancos, bancos.PorPagar).ShouldBe((67400m, 67400m, 5800m));
        bancos.Entradas.ShouldHaveSingleItem().Concepto.ShouldBe("Ventas de contado");
        bancos.Salidas.ShouldHaveSingleItem().Importe.ShouldBe(5800m);
        bancos.MesConciliado.ShouldBeNull();
        bancos.Avisos.ShouldContain(a => a.Contains("estados de cuenta"));
        bancos.Proyeccion.ShouldNotBeNull().Semanas.Count.ShouldBe(13);
        bancos.Capacidad.ShouldNotBeNull().Meses.ShouldBeGreaterThan(0);

        var riesgos = await ComoAsync(Usuario, () => _negocio.GetRiesgosAsync(_cliente, Dia.Year, Dia.Month));
        riesgos.Riesgos.Select(r => r.Clave).ShouldContain("F1");
        riesgos.Riesgos.ShouldAllBe(r => r.Nivel == "rojo" || r.Nivel == "ambar" || r.Nivel == "verde" || r.Nivel == "sin_datos");
    }

    private const string RfcCliente = "TMN010101AB1";

    private Task SubirCompraAsync(string uuid, string emisor, decimal cantidad, decimal precio) =>
        SubirCompraAsync(uuid, emisor, cantidad, precio, Dia);

    private Task SubirCompraAsync(string uuid, string emisor, decimal cantidad, decimal precio, DateTime Dia) =>
        ComoAsync(Usuario, () => GetRequiredService<IBovedaAppService>().SubirAsync(_cliente, TipoDeDocumento.Cfdi,
            new RemoteStreamContent(new MemoryStream(Encoding.UTF8.GetBytes(
                $"""<?xml version="1.0" encoding="UTF-8"?><cfdi:Comprobante xmlns:cfdi="http://www.sat.gob.mx/cfd/4" xmlns:tfd="http://www.sat.gob.mx/TimbreFiscalDigital" Version="4.0" Fecha="{Dia:yyyy-MM-dd}T10:00:00" Total="{cantidad * precio * 1.16m}" TipoDeComprobante="I"><cfdi:Emisor Rfc="{emisor}" Nombre="PROVEEDOR {emisor[..3]}"/><cfdi:Receptor Rfc="{RfcCliente}" Nombre="TIENDA"/><cfdi:Conceptos><cfdi:Concepto ClaveProdServ="31161500" ClaveUnidad="H87" Unidad="Pieza" Descripcion="Tornillo" Cantidad="{cantidad}" ValorUnitario="{precio}" Importe="{cantidad * precio}"/></cfdi:Conceptos><cfdi:Complemento><tfd:TimbreFiscalDigital UUID="{uuid}"/></cfdi:Complemento></cfdi:Comprobante>""")),
                uuid + ".xml", "application/xml"),
            Dia.Year, Dia.Month));

    [Fact]
    public async Task Compara_el_precio_del_mismo_producto_entre_proveedores()
    {
        await ComoAsync(Administrador, () => GetRequiredService<IPerfilFiscalAppService>().ResponderAsync(_cliente,
            new ResponderDatoDelPerfilDto { Campo = CamposDelPerfil.Rfc, Valor = RfcCliente }));
        await SubirCompraAsync("7A9619FF-8B86-D011-B42D-00C04FC96501", Proveedor, 100, 12m);
        await SubirCompraAsync("7A9619FF-8B86-D011-B42D-00C04FC96502", "BBB010101BBB", 100, 10m);

        var p = await ComoAsync(Usuario, () => _negocio.GetPreciosAsync(_cliente, Dia.Year, Dia.Month, null));
        p.HayRenglones.ShouldBeTrue();
        var tornillo = p.Productos.ShouldHaveSingleItem();
        (tornillo.Clave, tornillo.Cantidad, tornillo.Promedio).ShouldBe(("31161500", 200m, 11m));
        tornillo.Proveedores.First(x => x.ElMejor).Rfc.ShouldBe("BBB010101BBB");
        p.AhorroPosible.ShouldBe(200m);                    // (12 − 10) × 100
        tornillo.Referencia.ShouldBeNull();                // no hay otros cinco clientes

        var delProveedor = await ComoAsync(Usuario, () => _negocio.GetPreciosAsync(_cliente, Dia.Year, Dia.Month, Proveedor));
        delProveedor.Productos.ShouldHaveSingleItem();
        (await ComoAsync(Usuario, () => _negocio.GetPreciosAsync(_cliente, Dia.Year, Dia.Month, "ZZZ010101ZZZ"))).Productos.ShouldBeEmpty();

        // Lo que vende: una factura emitida por el cliente
        await ComoAsync(Usuario, () => GetRequiredService<IBovedaAppService>().SubirAsync(_cliente, TipoDeDocumento.Cfdi,
            new RemoteStreamContent(new MemoryStream(Encoding.UTF8.GetBytes(
                $"""<?xml version="1.0" encoding="UTF-8"?><cfdi:Comprobante xmlns:cfdi="http://www.sat.gob.mx/cfd/4" xmlns:tfd="http://www.sat.gob.mx/TimbreFiscalDigital" Version="4.0" Fecha="{Dia:yyyy-MM-dd}T12:00:00" Total="2320" TipoDeComprobante="I"><cfdi:Emisor Rfc="{RfcCliente}" Nombre="TIENDA"/><cfdi:Receptor Rfc="CCC010101CCC" Nombre="CONSTRUCTORA DE PRUEBA"/><cfdi:Conceptos><cfdi:Concepto ClaveProdServ="31161500" ClaveUnidad="H87" Unidad="Pieza" Descripcion="Tornillo" Cantidad="100" ValorUnitario="20" Importe="2000"/></cfdi:Conceptos><cfdi:Complemento><tfd:TimbreFiscalDigital UUID="7A9619FF-8B86-D011-B42D-00C04FC96503"/></cfdi:Complemento></cfdi:Comprobante>""")),
                "venta.xml", "application/xml"),
            Dia.Year, Dia.Month));
        var ventas = await ComoAsync(Usuario, () => _negocio.GetPreciosAsync(_cliente, Dia.Year, Dia.Month, null, "ventas"));
        ventas.Lado.ShouldBe("ventas");
        var vendido = ventas.Productos.ShouldHaveSingleItem();
        (vendido.Promedio, vendido.AhorroPosible).ShouldBe((20m, 0m));
        vendido.Proveedores.ShouldHaveSingleItem().Nombre.ShouldBe("CONSTRUCTORA DE PRUEBA");

        // El inventario: 10,000 de mercancía en 115.01, ventas sin costo de ventas registrado; y el tornillo, que compra y vende
        var inv = await ComoAsync(Usuario, () => _negocio.GetInventariosAsync(_cliente, Dia.Year, Dia.Month));
        (inv.HayInventario, inv.Saldo, inv.VentasDelAnio, inv.CostoDeVentasDelAnio).ShouldBe((true, 10000m, 20000m, 0m));
        inv.Cuentas.ShouldHaveSingleItem().Clave.ShouldBe("115.01");
        inv.Avisos.ShouldContain(x => x.Contains("costo de lo vendido"));
        var producto = inv.Productos.ShouldHaveSingleItem();
        (producto.Comprado, producto.CostoPromedio, producto.Vendido, producto.PrecioPromedio, producto.Margen, producto.Existencia)
            .ShouldBe((200m, 11m, 100m, 20m, 45m, 100m));
        producto.LentoMovimiento.ShouldBeFalse();
    }

    [Fact]
    public async Task Bancos_dice_cuanto_se_compra_en_dolares_y_cuanto_pegaria_una_subida()
    {
        await ComoAsync(Administrador, () => GetRequiredService<IPerfilFiscalAppService>().ResponderAsync(_cliente,
            new ResponderDatoDelPerfilDto { Campo = CamposDelPerfil.Rfc, Valor = RfcCliente }));
        // 100 piezas a 10 dólares con tipo de cambio de 18: 1,000 USD = 18,000 pesos
        await ComoAsync(Usuario, () => GetRequiredService<IBovedaAppService>().SubirAsync(_cliente, TipoDeDocumento.Cfdi,
            new RemoteStreamContent(new MemoryStream(Encoding.UTF8.GetBytes(
                $"""<?xml version="1.0" encoding="UTF-8"?><cfdi:Comprobante xmlns:cfdi="http://www.sat.gob.mx/cfd/4" xmlns:tfd="http://www.sat.gob.mx/TimbreFiscalDigital" Version="4.0" Fecha="{Dia:yyyy-MM-dd}T10:00:00" Total="1160" Moneda="USD" TipoCambio="18" TipoDeComprobante="I"><cfdi:Emisor Rfc="{Proveedor}" Nombre="IMPORTADORA"/><cfdi:Receptor Rfc="{RfcCliente}" Nombre="TIENDA"/><cfdi:Conceptos><cfdi:Concepto ClaveProdServ="31161500" ClaveUnidad="H87" Unidad="Pieza" Descripcion="Tornillo" Cantidad="100" ValorUnitario="10" Importe="1000"/></cfdi:Conceptos><cfdi:Complemento><tfd:TimbreFiscalDigital UUID="7A9619FF-8B86-D011-B42D-00C04FC96511"/></cfdi:Complemento></cfdi:Comprobante>""")),
                "usd.xml", "application/xml"),
            Dia.Year, Dia.Month));

        var b = await ComoAsync(Usuario, () => _negocio.GetBancosAsync(_cliente, Dia.Year, Dia.Month));
        var me = b.MonedaExtranjera.ShouldNotBeNull();
        (me.ComprasPesos, me.PorcentajeDeCompras).ShouldBe((18000m, 100m));
        var usd = me.Monedas.ShouldHaveSingleItem();
        (usd.Moneda, usd.ComprasOriginal, usd.Posicion, usd.Sensibilidad).ShouldBe(("USD", 1000m, -1000m, -1800m));
        b.Avisos.ShouldContain(a => a.Contains("si el USD sube 10 %"));
    }

    [Fact]
    public async Task Proveedores_senala_facturas_que_podrian_estar_repetidas()
    {
        await ComoAsync(Administrador, () => GetRequiredService<IPerfilFiscalAppService>().ResponderAsync(_cliente,
            new ResponderDatoDelPerfilDto { Campo = CamposDelPerfil.Rfc, Valor = RfcCliente }));
        // Dos facturas del mismo proveedor, el mismo día y por lo mismo, con folio distinto
        await SubirCompraAsync("7A9619FF-8B86-D011-B42D-00C04FC96521", Proveedor, 100, 12m);
        await SubirCompraAsync("7A9619FF-8B86-D011-B42D-00C04FC96522", Proveedor, 100, 12m);

        var p = await ComoAsync(Usuario, () => _negocio.GetProveedoresAsync(_cliente, Dia.Year, Dia.Month));
        var d = p.PosiblesDuplicados.ShouldHaveSingleItem();
        (d.Rfc, d.Importe).ShouldBe((Proveedor, 1200m));
        new[] { d.Uuid1, d.Uuid2 }.ShouldBe(["7A9619FF-8B86-D011-B42D-00C04FC96521", "7A9619FF-8B86-D011-B42D-00C04FC96522"], ignoreOrder: true);
        p.Avisos.ShouldContain(a => a.Contains("dos veces"));
    }

    [Fact]
    public async Task Bancos_trae_los_seguros_que_paga_por_la_clave_sat()
    {
        await ComoAsync(Administrador, () => GetRequiredService<IPerfilFiscalAppService>().ResponderAsync(_cliente,
            new ResponderDatoDelPerfilDto { Campo = CamposDelPerfil.Rfc, Valor = RfcCliente }));
        var sinSeguros = await ComoAsync(Usuario, () => _negocio.GetBancosAsync(_cliente, Dia.Year, Dia.Month));
        sinSeguros.Seguros.ShouldBeEmpty();

        await ComoAsync(Usuario, () => GetRequiredService<IBovedaAppService>().SubirAsync(_cliente, TipoDeDocumento.Cfdi,
            new RemoteStreamContent(new MemoryStream(Encoding.UTF8.GetBytes(
                $"""<?xml version="1.0" encoding="UTF-8"?><cfdi:Comprobante xmlns:cfdi="http://www.sat.gob.mx/cfd/4" xmlns:tfd="http://www.sat.gob.mx/TimbreFiscalDigital" Version="4.0" Fecha="{Dia:yyyy-MM-dd}T10:00:00" Total="6960" TipoDeComprobante="I"><cfdi:Emisor Rfc="SEG010101AB1" Nombre="ASEGURADORA DE PRUEBA"/><cfdi:Receptor Rfc="{RfcCliente}" Nombre="TIENDA"/><cfdi:Conceptos><cfdi:Concepto ClaveProdServ="84131501" ClaveUnidad="E48" Unidad="Servicio" Descripcion="Prima seguro de incendio" Cantidad="1" ValorUnitario="6000" Importe="6000"/></cfdi:Conceptos><cfdi:Complemento><tfd:TimbreFiscalDigital UUID="7A9619FF-8B86-D011-B42D-00C04FC96531"/></cfdi:Complemento></cfdi:Comprobante>""")),
                "seguro.xml", "application/xml"),
            Dia.Year, Dia.Month));

        var b = await ComoAsync(Usuario, () => _negocio.GetBancosAsync(_cliente, Dia.Year, Dia.Month));
        var s = b.Seguros.ShouldHaveSingleItem();
        (s.Ramo, s.Aseguradora, s.Pagado, s.Facturas).ShouldBe(("Edificio o contenidos (daños, incendio)", "ASEGURADORA DE PRUEBA", 6000m, 1));
    }

    [Fact]
    public async Task Proveedores_junta_los_pagos_que_se_repiten_cada_mes()
    {
        await ComoAsync(Administrador, () => GetRequiredService<IPerfilFiscalAppService>().ResponderAsync(_cliente,
            new ResponderDatoDelPerfilDto { Campo = CamposDelPerfil.Rfc, Valor = RfcCliente }));
        // El mismo proveedor, por lo mismo, tres meses seguidos
        await SubirCompraAsync("7A9619FF-8B86-D011-B42D-00C04FC96531", Proveedor, 100, 12m, Dia.AddMonths(-2));
        await SubirCompraAsync("7A9619FF-8B86-D011-B42D-00C04FC96532", Proveedor, 100, 12m, Dia.AddMonths(-1));
        await SubirCompraAsync("7A9619FF-8B86-D011-B42D-00C04FC96533", Proveedor, 100, 12m);

        var p = await ComoAsync(Usuario, () => _negocio.GetProveedoresAsync(_cliente, Dia.Year, Dia.Month));
        var r = p.Recurrentes.ShouldHaveSingleItem();
        (r.Rfc, r.Meses, r.ImporteTipico, r.Concepto).ShouldBe((Proveedor, 3, 1200m, "Tornillo"));
        p.Avisos.ShouldContain(a => a.Contains("contrato por escrito"));
    }

    [Fact]
    public async Task El_cliente_registra_un_permiso_y_el_despacho_lo_confirma()
    {
        var permisos = GetRequiredService<AuxiliarContable.Permisos.IPermisosAppService>();
        var hoy = DateOnly.FromDateTime(DateTime.Today);
        var p = await ComoAsync(Usuario, () => permisos.GuardarRegistroAsync(_cliente, new AuxiliarContable.Permisos.GuardarRegistroDePermisoDto
        {
            Clave = "M-FUNC", Folio = "LF-123", Vence = hoy.AddDays(20),
        }));
        var r = p.Registros.ShouldHaveSingleItem();
        (r.Nombre, r.CapturadoPor, r.Confirmado, r.Estado, r.Dias).ShouldBe(("Licencia de funcionamiento", "cliente", false, "por_vencer", 20));
        p.EsDespacho.ShouldBeFalse();

        var confirmado = await ComoAsync(Administrador, () => permisos.ConfirmarRegistroAsync(_cliente, r.Id));
        confirmado.Registros.ShouldHaveSingleItem().Confirmado.ShouldBeTrue();
        await Should.ThrowAsync<Volo.Abp.UserFriendlyException>(() => ComoAsync(Usuario, () => permisos.ConfirmarRegistroAsync(_cliente, r.Id)));

        var elegido = await ComoAsync(Usuario, () => permisos.ElegirAsync(_cliente, new AuxiliarContable.Permisos.ElegirGiroYMunicipioDto { Giro = "BAR", Municipio = "Cuernavaca" }));
        (elegido.Cubierto, elegido.Municipio, elegido.Giro).ShouldBe((true, "Cuernavaca", "BAR"));
        elegido.SinRegistro.ShouldContain("M-ALC");

        var quitado = await ComoAsync(Usuario, () => permisos.QuitarRegistroAsync(_cliente, r.Id));
        quitado.Registros.ShouldBeEmpty();
    }

    [Fact]
    public async Task Marcar_un_cliente_como_gobierno_se_guarda_y_valida_el_nivel()
    {
        var c = await ComoAsync(Usuario, () => _negocio.MarcarGobiernoAsync(_cliente, Dia.Year, Dia.Month,
            new MarcarGobiernoDto { Rfc = "MCU010101AB1", Nivel = "municipal" }));
        c.ShouldNotBeNull();
        await Should.ThrowAsync<Volo.Abp.UserFriendlyException>(() => ComoAsync(Usuario, () => _negocio.MarcarGobiernoAsync(_cliente, Dia.Year, Dia.Month,
            new MarcarGobiernoDto { Rfc = "MCU010101AB1", Nivel = "galactico" })));
        await ComoAsync(Usuario, () => _negocio.MarcarGobiernoAsync(_cliente, Dia.Year, Dia.Month, new MarcarGobiernoDto { Rfc = "MCU010101AB1", Nivel = "" }));
    }

    [Fact]
    public async Task Lo_de_otro_cliente_no_existe()
    {
        var otro = await CrearOrganizacionAsync("Otra tienda");
        await Should.ThrowAsync<EntityNotFoundException>(() => ComoAsync(Usuario, () => _negocio.GetBalanceAsync(otro, Dia.Year, Dia.Month)));
        await Should.ThrowAsync<EntityNotFoundException>(() => ComoAsync(Usuario, () => _negocio.GetResultadosAsync(otro, Dia.Year, Dia.Month)));
        await Should.ThrowAsync<EntityNotFoundException>(() => ComoAsync(Usuario, () => _negocio.GetFlujosAsync(otro, Dia.Year, Dia.Month)));
        await Should.ThrowAsync<EntityNotFoundException>(() => ComoAsync(Usuario, () => _negocio.GetCapitalAsync(otro, Dia.Year, Dia.Month)));
        await Should.ThrowAsync<EntityNotFoundException>(() => ComoAsync(Usuario, () => _negocio.GetNotasAsync(otro, Dia.Year, Dia.Month)));
        await Should.ThrowAsync<EntityNotFoundException>(() => ComoAsync(Usuario, () => _negocio.GetPaqueteAsync(otro, Dia.Year, Dia.Month, "pdf")));
        await Should.ThrowAsync<EntityNotFoundException>(() => ComoAsync(Usuario, () => _negocio.GetActividadesAsync(otro, Dia.Year, Dia.Month)));
        await Should.ThrowAsync<EntityNotFoundException>(() => ComoAsync(Usuario, () => _negocio.GuardarRestriccionesAsync(otro, new RestriccionesDelPatrimonioDto())));
        await Should.ThrowAsync<EntityNotFoundException>(() => ComoAsync(Usuario, () => _negocio.GuardarTextoDeNotaAsync(otro, new TextoDeNotaDto { Anio = Dia.Year, Clave = "actividad", Texto = "x" })));
        await Should.ThrowAsync<EntityNotFoundException>(() => ComoAsync(Usuario, () => _negocio.GetInventariosAsync(otro, Dia.Year, Dia.Month)));
        await Should.ThrowAsync<EntityNotFoundException>(() => ComoAsync(Usuario, () => _negocio.GetArrendamientosAsync(otro, Dia.Year, Dia.Month)));
        // Sin rentas registradas, la lista viene vacía y lo explica
        var rentas = await ComoAsync(Usuario, () => _negocio.GetArrendamientosAsync(_cliente, Dia.Year, Dia.Month));
        rentas.Arrendadores.ShouldBeEmpty();
        rentas.Avisos.ShouldContain(x => x.Contains("No hay rentas"));

        // El negocio dice quién es su arrendador (socio, de la sucursal centro): aparece aunque no tenga pólizas
        await ComoAsync(Usuario, () => _negocio.GuardarRentasAsync(_cliente, new DeclaracionDeRentasDto
        {
            Arrendadores = [new() { Rfc = "PEPJ800101AB1", Nombre = "Juan Pérez", Local = "Sucursal centro", Relacion = "socio" }],
        }));
        rentas = await ComoAsync(Usuario, () => _negocio.GetArrendamientosAsync(_cliente, Dia.Year, Dia.Month));
        var juan = rentas.Arrendadores.ShouldHaveSingleItem();
        (juan.Declarado, juan.ParteRelacionada, juan.Local).ShouldBe((true, true, "Sucursal centro"));
        juan.Avisos.ShouldContain(x => x.Contains("art. 179 LISR"));

        // O que no paga renta: deja de preguntarlo
        await ComoAsync(Usuario, () => _negocio.GuardarRentasAsync(_cliente, new DeclaracionDeRentasDto { SinRenta = "casa" }));
        rentas = await ComoAsync(Usuario, () => _negocio.GetArrendamientosAsync(_cliente, Dia.Year, Dia.Month));
        rentas.Avisos.ShouldContain(x => x.Contains("el negocio está en tu casa"));
        (await ComoAsync(Usuario, () => _negocio.GetRentasDeclaradasAsync(_cliente))).SinRenta.ShouldBe("casa");
        await Should.ThrowAsync<EntityNotFoundException>(() => ComoAsync(Usuario, () => _negocio.GuardarRentasAsync(otro, new DeclaracionDeRentasDto())));
        await Should.ThrowAsync<EntityNotFoundException>(() => ComoAsync(Usuario, () => _negocio.GetProveedorAsync(_cliente, Dia.Year, Dia.Month, "ZZZ010101ZZZ")));
    }
}
