using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using AuxiliarContable.LeyesDelCliente;
using AuxiliarContable.MotorFiscal;
using AuxiliarContable.Organizaciones;
using AuxiliarContable.PerfilesFiscales;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Content;
using Xunit;

namespace AuxiliarContable;

/// <summary>
/// «Mis leyes»: el cliente sube su ley estatal, el trabajador la lee y la analiza contra su perfil (sin RFC), el despacho
/// decide cada hallazgo y lo aceptado reemplaza al valor del sistema solo para ese cliente.
/// </summary>
public class LeyesDelClienteIntegrationTests : ConJerarquiaTestBase
{
    private readonly ILeyesDelClienteAppService _leyes;
    private readonly MotorFiscalDePrueba _motor;
    private Guid _cliente;
    private Guid _otro;

    public LeyesDelClienteIntegrationTests(PostgresFixture fixture) : base(fixture)
    {
        _leyes = GetRequiredService<ILeyesDelClienteAppService>();
        _motor = (MotorFiscalDePrueba)GetRequiredService<IMotorFiscal>();
    }

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _motor.Reiniciar();
        _cliente = await CrearOrganizacionAsync("Panadería de prueba");
        _otro = await CrearOrganizacionAsync("Otro cliente");
        await WithUnitOfWorkAsync(() => GetRequiredService<MembresiasDeOrganizacion>().AgregarAsync(_cliente, Usuario.Id, RolEnOrganizacion.Miembro));
        await PonerAsync(CamposDelPerfil.Rfc, "GODE561231GR8");
        await PonerAsync(CamposDelPerfil.TipoDePersona, "moral");
        await PonerAsync(CamposDelPerfil.ActividadesEconomicas, "[\"Panificación tradicional (100 %)\"]");
        await PonerAsync(CamposDelPerfil.DomicilioFiscal, "Av. Juárez 100, Centro, Guadalajara, Jalisco, 44100");
        await PonerAsync(CamposDelPerfil.TieneTrabajadores, "si");
    }

    private Task PonerAsync(string campo, string valor) =>
        ComoAsync(Administrador, () => GetRequiredService<IPerfilFiscalAppService>().ResponderAsync(_cliente,
            new ResponderDatoDelPerfilDto { Campo = campo, Valor = valor }));

    private static IRemoteStreamContent Pdf(string texto, string nombre = "ley_hacienda.pdf") =>
        new RemoteStreamContent(new MemoryStream(Encoding.UTF8.GetBytes("%PDF-1.7 " + texto)), nombre, "application/pdf");

    private Task<int> ProcesarAsync() => WithUnitOfWorkAsync(() => GetRequiredService<ProcesadorDeLeyesDelCliente>().ProcesarAsync());

    [Fact]
    public async Task El_despacho_ve_las_leyes_que_subieron_los_clientes_y_cuales_actualizar()
    {
        await ComoAsync(Usuario, () => _leyes.SubirAsync(_cliente, Pdf("ley de ingresos 2025"), "municipal", "JAL", "Zapopan",
            "Ley de Ingresos del Municipio de Zapopan para el ejercicio 2025"));
        await Should.ThrowAsync<Volo.Abp.Authorization.AbpAuthorizationException>(() => ComoAsync(Usuario, () => _leyes.GetPorActualizarAsync()));

        var lista = await ComoAsync(Administrador, () => _leyes.GetPorActualizarAsync());
        var ley = lista.ShouldHaveSingleItem();
        (ley.Cliente, ley.Municipio, ley.Situacion).ShouldBe(("Panadería de prueba", "Zapopan", DateTime.Now.Year > 2025 ? "por_actualizar" : "al_dia"));
    }

    [Fact]
    public async Task El_cliente_sube_el_despacho_decide_y_lo_aceptado_reemplaza_al_sistema()
    {
        // El cliente sube; el estado se propone del domicilio fiscal
        var mias = await ComoAsync(Usuario, () => _leyes.GetMisLeyesAsync(_cliente));
        mias.EsDelDespacho.ShouldBeFalse();
        mias.EstadoDelCliente.ShouldBe("JAL");
        mias.Mensaje.ShouldContain("sube las leyes en este apartado");
        await Should.ThrowAsync<UserFriendlyException>(() => ComoAsync(Usuario, () =>
            _leyes.SubirAsync(_cliente, new RemoteStreamContent(new MemoryStream(Encoding.UTF8.GetBytes("hola")), "x.txt", "text/plain"), "estatal")));
        await Should.ThrowAsync<UserFriendlyException>(() => ComoAsync(Usuario, () => _leyes.SubirAsync(_cliente, Pdf("a"), "municipal", "JAL")));
        await Should.ThrowAsync<UserFriendlyException>(() => ComoAsync(Usuario, () => _leyes.SubirAsync(_cliente, Pdf("a"), "estatal", "XX")));
        var ley = await ComoAsync(Usuario, () => _leyes.SubirAsync(_cliente, Pdf("ley de hacienda"), "estatal", "JAL", null, "Ley de hacienda"));
        ley.Lectura.ShouldBe("Pendiente");
        await Should.ThrowAsync<UserFriendlyException>(() => ComoAsync(Usuario, () => _leyes.SubirAsync(_cliente, Pdf("ley de hacienda"), "estatal", "JAL")));

        // Lo ajeno no se ve (404)
        await Should.ThrowAsync<Volo.Abp.Domain.Entities.EntityNotFoundException>(() => ComoAsync(Usuario, () => _leyes.GetMisLeyesAsync(_otro)));

        // Primera vuelta: lee y analiza (perfil sin RFC, con el estado y los valores del sistema)
        (await ProcesarAsync()).ShouldBe(2);
        var (docs, perfil, sistema) = _motor.LeyesAnalizadas.ShouldHaveSingleItem();
        docs.ShouldHaveSingleItem().Length.ShouldBe(64);
        perfil["estado"].ShouldBe("JAL");
        perfil["giro"]!.ToString()!.ShouldContain("Panificación");
        System.Text.Json.JsonSerializer.Serialize(perfil).ShouldNotContain("GODE561231GR8");
        sistema.ShouldContainKey("isn_dia");

        // Nada cambió: no se vuelve a llamar a Claude
        (await ProcesarAsync()).ShouldBe(0);
        _motor.LeyesAnalizadas.Count.ShouldBe(1);

        var d = await ComoAsync(Usuario, () => _leyes.GetMisLeyesAsync(_cliente));
        var l = d.Leyes.ShouldHaveSingleItem();
        l.Lectura.ShouldBe("Lista");
        l.Analisis.ShouldBe("analizada");
        l.Titulo.ShouldBe("LEY DE HACIENDA DEL ESTADO DE PRUEBA");
        d.Hallazgos.Count.ShouldBe(3);
        d.Hallazgos.ShouldAllBe(h => h.Decision == "Propuesto");

        // Solo el despacho decide
        var tasa = d.Hallazgos.Single(h => h.Clave == LeyesDelClienteConsts.IsnTasa);
        await Should.ThrowAsync<AbpAuthorizationException>(() => ComoAsync(Usuario, () =>
            _leyes.DecidirAsync(_cliente, tasa.Id, new DecidirHallazgoDto { Aceptar = true })));
        (await ComoAsync(Administrador, () => _leyes.DecidirAsync(_cliente, tasa.Id, new DecidirHallazgoDto { Aceptar = true }))).Decision.ShouldBe("Aceptado");
        var dia = d.Hallazgos.Single(h => h.Clave == LeyesDelClienteConsts.IsnDia);
        await ComoAsync(Administrador, () => _leyes.DecidirAsync(_cliente, dia.Id, new DecidirHallazgoDto { Aceptar = true }));
        var pc = d.Hallazgos.Single(h => h.Tema == "proteccion_civil");
        await ComoAsync(Administrador, () => _leyes.DecidirAsync(_cliente, pc.Id, new DecidirHallazgoDto { Aceptar = true }));

        var ajustes = await WithUnitOfWorkAsync(() => GetRequiredService<AjustesDeLeyes>().DeAsync(_cliente));
        ajustes.IsnTasa!.Numero.ShouldBe(0.025m);
        ajustes.IsnTasa.Fundamento.ShouldContain("Artículo 3");
        ajustes.IsnDia!.Numero.ShouldBe(12m);
        ajustes.RecargosTasa.ShouldBeNull();
        ajustes.Obligaciones.ShouldHaveSingleItem().Titulo.ShouldBe("Dictamen de protección civil");
        (await WithUnitOfWorkAsync(() => GetRequiredService<AjustesDeLeyes>().DeAsync(_otro))).Vacio.ShouldBeTrue();

        // Si el perfil cambia, la ley se vuelve a analizar sola; lo ya decidido se queda sin duplicarse
        await PonerAsync(CamposDelPerfil.ActividadesEconomicas, "[\"Panificación tradicional (60 %)\",\"Cafetería (40 %)\"]");
        (await ProcesarAsync()).ShouldBe(1);
        _motor.LeyesAnalizadas.Count.ShouldBe(2);
        var d2 = await ComoAsync(Administrador, () => _leyes.GetMisLeyesAsync(_cliente));
        d2.EsDelDespacho.ShouldBeTrue();
        d2.Hallazgos.Count.ShouldBe(3);
        d2.Hallazgos.Count(h => h.Decision == "Aceptado").ShouldBe(3);

        // Preguntar
        var p = await ComoAsync(Usuario, () => _leyes.PreguntarAsync(_cliente, new PreguntarSobreLeyesDto { Pregunta = "¿Hasta qué día pago el ISN?" }));
        p.Estado.ShouldBe("Pendiente");
        (await ProcesarAsync()).ShouldBe(1);
        var contestada = (await ComoAsync(Usuario, () => _leyes.GetMisLeyesAsync(_cliente))).Preguntas.ShouldHaveSingleItem();
        contestada.Estado.ShouldBe("Lista");
        contestada.Respuesta!.ShouldContain("día 12");

        // Si el motor perdió la lectura, se le vuelve a mandar el PDF
        _motor.LeyesLeidas.Clear();
        await ComoAsync(Administrador, () => _leyes.ReanalizarAsync(_cliente, l.Id));
        (await ProcesarAsync()).ShouldBe(1);          // análisis -> 404 -> vuelve a leer
        (await ProcesarAsync()).ShouldBe(2);          // lee y analiza
        _motor.LeyesAnalizadas.Count.ShouldBe(3);

        // Con valores aceptados, el cliente no la puede quitar; el despacho sí, y deja de contar
        await Should.ThrowAsync<UserFriendlyException>(() => ComoAsync(Usuario, () => _leyes.EliminarAsync(_cliente, l.Id)));
        await ComoAsync(Administrador, () => _leyes.EliminarAsync(_cliente, l.Id));
        (await WithUnitOfWorkAsync(() => GetRequiredService<AjustesDeLeyes>().DeAsync(_cliente))).Vacio.ShouldBeTrue();
    }

    [Fact]
    public async Task Un_valor_absurdo_no_se_puede_aceptar_y_el_motor_caido_se_reintenta()
    {
        _motor.AnalisisDeLeyes = _motor.AnalisisDeLeyes.Replace("\"valor_numerico\":0.025", "\"valor_numerico\":2.5");
        await ComoAsync(Usuario, () => _leyes.SubirAsync(_cliente, Pdf("otra ley"), "estatal", "JAL"));
        (await ProcesarAsync()).ShouldBe(2);
        var tasa = (await ComoAsync(Administrador, () => _leyes.GetMisLeyesAsync(_cliente))).Hallazgos.Single(h => h.Clave == LeyesDelClienteConsts.IsnTasa);
        await Should.ThrowAsync<UserFriendlyException>(() => ComoAsync(Administrador, () =>
            _leyes.DecidirAsync(_cliente, tasa.Id, new DecidirHallazgoDto { Aceptar = true })));

        _motor.Caido = true;
        await ComoAsync(Usuario, () => _leyes.SubirAsync(_cliente, Pdf("tercera ley"), "municipal", "JAL", "Zapopan", "Reglamento de comercio"));
        (await ProcesarAsync()).ShouldBe(0);
        var caida = (await ComoAsync(Usuario, () => _leyes.GetMisLeyesAsync(_cliente))).Leyes.First(x => x.Municipio == "Zapopan");
        caida.Lectura.ShouldBe("Pendiente");
        caida.Error!.ShouldContain("no respondió");
    }

    [Fact]
    public async Task Las_leyes_que_le_aplican_y_usar_la_que_ya_tenemos_sin_subirla()
    {
        await PonerAsync(CamposDelPerfil.Nombre, "PANADERIA DE PRUEBA S.C.");
        await PonerAsync(CamposDelPerfil.TieneEstablecimiento, "si");
        await PonerAsync(CamposDelPerfil.ContrataConGobierno, "no");

        var r = await ComoAsync(Usuario, () => _leyes.GetQueTeAplicanAsync(_cliente));
        r.Estado.ShouldBe("JAL");
        r.Aviso.ShouldBeNull();
        r.Historico.ShouldNotBeNull();
        r.Fuentes.ShouldHaveSingleItem().Url.ShouldStartWith("https://");
        var pc = r.Leyes.Single(x => x.Id == "proteccion_civil");
        pc.Disponible.ShouldBeTrue();
        pc.NombreOficial.ShouldBe("Ley Estatal de Protección Civil de Prueba");
        pc.EnMisLeyes.ShouldBeNull();
        var mr = r.Leyes.Single(x => x.Id == "mejora_regulatoria");
        mr.Estatus.ShouldBe("pendiente");
        var lt = mr.LoTratan.ShouldHaveSingleItem(); // sin reglamento propio: quién lo trata y dónde
        lt.Nombre.ShouldBe("Bando de Policía y Gobierno");
        lt.Donde.ShouldBe("arts. 27, 126");
        lt.Id.ShouldBe("m_bando");

        // Al motor va el perfil sin nombre ni RFC: solo la forma jurídica y los disparadores contestados
        var (perfil, estado) = _motor.CatalogosPedidos.ShouldHaveSingleItem();
        estado.ShouldBe("JAL");
        perfil["forma_juridica"].ShouldBe("S.C.");
        perfil["tiene_establecimiento"].ShouldBe(true);
        perfil["contrata_gobierno"].ShouldBe(false);
        perfil.ContainsKey("tiene_vehiculos").ShouldBeFalse();
        perfil.Values.OfType<string>().ShouldNotContain(v => v.Contains("PANADERIA") || v.Contains("GODE561231GR8"));

        // La usa sin subirla: entra leída a Mis leyes, sin documento en la bóveda, y se analiza igual
        var ley = await ComoAsync(Usuario, () => _leyes.UsarDeLaBibliotecaAsync(_cliente, "proteccion_civil"));
        ley.Biblioteca.ShouldBe("JAL/proteccion_civil");
        ley.Lectura.ShouldBe("Lista");
        ley.DocumentoId.ShouldBe(Guid.Empty);
        await Should.ThrowAsync<UserFriendlyException>(() => ComoAsync(Usuario, () => _leyes.UsarDeLaBibliotecaAsync(_cliente, "proteccion_civil")));
        await Should.ThrowAsync<UserFriendlyException>(() => ComoAsync(Usuario, () => _leyes.UsarDeLaBibliotecaAsync(_cliente, "mejora_regulatoria")));
        await Should.ThrowAsync<UserFriendlyException>(() => ComoAsync(Usuario, () => _leyes.UsarDeLaBibliotecaAsync(_cliente, "../x")));
        (await ComoAsync(Usuario, () => _leyes.GetQueTeAplicanAsync(_cliente))).Leyes.Single(x => x.Id == "proteccion_civil").EnMisLeyes.ShouldBe(ley.Id);

        (await ProcesarAsync()).ShouldBe(1);
        _motor.LeyesAnalizadas.ShouldHaveSingleItem().Documentos.ShouldHaveSingleItem();

        // Si el motor perdió su lectura, la vuelve a leer de su copia (no hay PDF que mandar)
        _motor.LeyesLeidas.Clear();
        await ComoAsync(Administrador, () => _leyes.ReanalizarAsync(_cliente, ley.Id));
        (await ProcesarAsync()).ShouldBe(1);          // análisis -> 404 -> vuelve a leer
        (await ProcesarAsync()).ShouldBe(2);          // lee de la biblioteca y analiza
        _motor.LeyesAnalizadas.Count.ShouldBe(2);

        // Municipal: del domicilio solo viaja colonia, municipio y estado; la norma municipal se usa igual, con la clave INEGI
        perfil["domicilio"].ShouldBe("Centro, Guadalajara, Jalisco");
        var q = await ComoAsync(Usuario, () => _leyes.GetQueTeAplicanAsync(_cliente));
        q.Municipio.ShouldBe("Guadalajara");
        q.HistoricoMunicipal.ShouldNotBeNull();
        var pcm = q.Leyes.Single(x => x.Id == "m_proteccion_civil");
        pcm.Ambito.ShouldBe("municipal");
        pcm.Clasificacion.ShouldBe("actividad");
        var mun = await ComoAsync(Usuario, () => _leyes.UsarDeLaBibliotecaAsync(_cliente, "m_proteccion_civil"));
        mun.Biblioteca.ShouldBe("JAL/14039/m_proteccion_civil");
        mun.Ambito.ShouldBe("municipal");
        mun.Municipio.ShouldBe("Guadalajara");
        (await ComoAsync(Usuario, () => _leyes.GetQueTeAplicanAsync(_cliente))).Leyes.Single(x => x.Id == "m_proteccion_civil").EnMisLeyes.ShouldBe(mun.Id);
        await Should.ThrowAsync<UserFriendlyException>(() => ComoAsync(Usuario, () => _leyes.UsarDeLaBibliotecaAsync(_cliente, "m_proteccion_civil")));

        // Otro cliente no la ve ni la usa por él
        await Should.ThrowAsync<Volo.Abp.Domain.Entities.EntityNotFoundException>(() => ComoAsync(Usuario, () => _leyes.GetQueTeAplicanAsync(_otro)));
    }

    [Fact]
    public async Task Cobertura_municipal_aviso_al_cliente_y_reporte_del_despacho()
    {
        // El cliente en un municipio cubierto no recibe aviso; el alcance (sin trámites presenciales salvo Morelos) siempre
        (await ComoAsync(Usuario, () => _leyes.GetQueTeAplicanAsync(_cliente))).AvisoMunicipal.ShouldBeNull();
        (await ComoAsync(Usuario, () => _leyes.GetMisLeyesAsync(_cliente))).Alcance.ShouldContain("Morelos");
        LeyesDelClienteAppService.AvisoMunicipal("Acatic", "no_cubierto")!.ShouldContain("solo tenemos conocimiento de lo federal y lo estatal");
        LeyesDelClienteAppService.AvisoMunicipal(null, null)!.ShouldContain("No pudimos saber tu municipio");
        LeyesDelClienteAppService.AvisoMunicipal("Uruapan", "parcial")!.ShouldContain("solo tenemos algunos reglamentos");
        LeyesDelClienteAppService.AvisoMunicipal("Uruapan", "sin_fuente")!.ShouldContain("solo tenemos conocimiento de lo federal y lo estatal");

        // Reporte: solo el despacho; trae criterio, estados y los clientes fuera de cobertura (sin mandar nombres al motor)
        var reporte = GetRequiredService<ICoberturaMunicipalAppService>();
        await Should.ThrowAsync<AbpAuthorizationException>(() => ComoAsync(Usuario, () => reporte.GetReporteAsync()));
        await ComoAsync(Administrador, () => GetRequiredService<IPerfilFiscalAppService>().ResponderAsync(_otro,
            new ResponderDatoDelPerfilDto { Campo = CamposDelPerfil.DomicilioFiscal, Valor = "Calle 2 #5, Centro, Acatic, Jalisco, 45470" }));
        var r = await ComoAsync(Administrador, () => reporte.GetReporteAsync());
        r.Criterio.ShouldNotBeNull();
        r.Estados.ShouldHaveSingleItem().NoCubiertos.ShouldContain("Acatic");
        r.Clientes.ShouldContain(c => c.OrganizacionId == _otro && c.Cobertura == "no_cubierto" && c.Municipio == "Acatic");
        r.Clientes.ShouldNotContain(c => c.OrganizacionId == _cliente);
        var enviados = _motor.DomiciliosPedidos.ShouldHaveSingleItem();
        enviados.ShouldAllBe(d => !((string)d["domicilio"]!).Contains('5') && !((string)d["domicilio"]!).Contains("Calle"));
    }

    [Fact]
    public async Task Mapa_de_control_balance_expediente_y_prioridad_del_vigia()
    {
        var mapa = GetRequiredService<ICoberturaMunicipalAppService>();
        await ComoAsync(Administrador, () => GetRequiredService<IPerfilFiscalAppService>().ResponderAsync(_otro,
            new ResponderDatoDelPerfilDto { Campo = CamposDelPerfil.DomicilioFiscal, Valor = "Calle 2 #5, Centro, Acatic, Jalisco, 45470" }));

        // Balance contra el catálogo y municipios no elegidos con su motivo
        var r = await ComoAsync(Administrador, () => mapa.GetReporteAsync());
        r.Elegidos.ShouldBe(2);
        r.UniversoMunicipal.ShouldBe(40);
        r.MotivosFuera["chico"].ShouldContain("30 000");
        var jal = r.Estados.ShouldHaveSingleItem();
        jal.Estatal.Completo.ShouldBeTrue();
        jal.Estatal.NoAplicaPorNoExistir.ShouldBe(8);
        var gdl = jal.ConFicha.ShouldHaveSingleItem();
        (gdl.Nombre, gdl.Nivel, gdl.NoAplica, gdl.NoAplicaPorOtraAutoridad, gdl.NoEncontrado).ShouldBe(("Guadalajara", "cubierto", 36, 30, 1));
        jal.NoElegidos.ShouldHaveSingleItem().Motivo.ShouldBe("chico");

        // Expediente norma por norma: solo el despacho; estado desconocido o mal escrito = 404; una url que no es web no pasa
        await Should.ThrowAsync<AbpAuthorizationException>(() => ComoAsync(Usuario, () => mapa.GetExpedienteAsync("JAL")));
        await Should.ThrowAsync<Volo.Abp.Domain.Entities.EntityNotFoundException>(() => ComoAsync(Administrador, () => mapa.GetExpedienteAsync("OAX")));
        await Should.ThrowAsync<Volo.Abp.Domain.Entities.EntityNotFoundException>(() => ComoAsync(Administrador, () => mapa.GetExpedienteAsync("../x")));
        var x = await ComoAsync(Administrador, () => mapa.GetExpedienteAsync("jal"));
        var rastro = x.Municipios.ShouldHaveSingleItem().Normas.ShouldHaveSingleItem();
        (rastro.Clase, rastro.Nota, rastro.Url).ShouldBe(("no_aplica", "No tiene rastro municipal", null));
        rastro.Motivo!.ShouldStartWith("B)");

        // Prioridad del vigía: solo carpetas «EDO/municipio», sin nombres ni domicilios; solo el despacho
        await Should.ThrowAsync<AbpAuthorizationException>(() => ComoAsync(Usuario, () => mapa.GetPrioridadDelVigiaAsync()));
        var p = await ComoAsync(Administrador, () => mapa.GetPrioridadDelVigiaAsync());
        p.Municipios.ShouldContain("JAL/acatic");
        p.Municipios.ShouldBeUnique();
        p.Municipios.ShouldAllBe(m => System.Text.RegularExpressions.Regex.IsMatch(m, "^[A-Z]{2,5}/[a-z0-9_]+$"));

        _motor.Caido = true;
        (await ComoAsync(Administrador, () => mapa.GetPrioridadDelVigiaAsync())).Aviso.ShouldNotBeNull();
        await Should.ThrowAsync<UserFriendlyException>(() => ComoAsync(Administrador, () => mapa.GetExpedienteAsync("JAL")));
        _motor.Caido = false;
    }

    [Theory]
    [InlineData("PANADERIA DE PRUEBA S.C.", "S.C.")]
    [InlineData("CONSTRUCTORA DEL CENTRO, S.A. DE C.V.", "S.A. DE C.V.")]
    [InlineData("AMIGOS DEL BOSQUE A.C.", "A.C.")]
    [InlineData("SERVICIOS INTEGRALES S. DE R.L. DE C.V.", "S. DE R.L. DE C.V.")]
    [InlineData("TRACTORES Y MAS", null)]
    [InlineData("", null)]
    public void Solo_viaja_la_forma_juridica(string razon, string? forma) =>
        ProcesadorDeLeyesDelCliente.FormaJuridica(razon).ShouldBe(forma);

    [Theory]
    [InlineData("Av. Juárez 100, Centro, Guadalajara, Jalisco, 44100", "Centro, Guadalajara, Jalisco")]
    [InlineData("CALLE 5 NUM 23 INT 4, COL. DEL VALLE, SAN PEDRO GARZA GARCIA, NUEVO LEON, C.P. 66220", "COL. DEL VALLE, SAN PEDRO GARZA GARCIA, NUEVO LEON")]
    [InlineData("", null)]
    public void Del_domicilio_solo_viaja_el_final_sin_numeros(string domicilio, string? esperado) =>
        ProcesadorDeLeyesDelCliente.DomicilioSinCalle(domicilio).ShouldBe(esperado);
}
