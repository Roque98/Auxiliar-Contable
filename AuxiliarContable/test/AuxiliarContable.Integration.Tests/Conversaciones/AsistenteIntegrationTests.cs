using System;
using System.Linq;
using System.Threading.Tasks;
using AuxiliarContable.Conversaciones;
using AuxiliarContable.Identity;
using AuxiliarContable.IA;
using AuxiliarContable.Organizaciones;
using AuxiliarContable.PerfilesFiscales;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.SettingManagement;
using Xunit;

namespace AuxiliarContable;

/// <summary>
/// El chat contra PostgreSQL real con un modelo programado: el bucle de herramientas, que lo
/// que guarda el asistente pasa por las mismas reglas y permisos que la pantalla, y que el
/// cliente activo lo fija el código.
/// </summary>
public class AsistenteIntegrationTests : ConJerarquiaTestBase
{
    private readonly IAsistenteAppService _asistente;
    private readonly IPerfilFiscalAppService _perfil;
    private readonly ModeloConversacionalDePrueba _modelo;
    private Guid _cliente;
    private Guid _otroCliente;
    private Volo.Abp.Identity.IdentityUser _lector = null!;

    public AsistenteIntegrationTests(PostgresFixture fixture) : base(fixture)
    {
        _asistente = GetRequiredService<IAsistenteAppService>();
        _perfil = GetRequiredService<IPerfilFiscalAppService>();
        _modelo = (ModeloConversacionalDePrueba)GetRequiredService<IModeloConversacional>();
    }

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _modelo.Reiniciar();
        _cliente = await CrearOrganizacionAsync("Panadería Lupita");
        _otroCliente = await CrearOrganizacionAsync("Otro cliente");
        _lector = await CrearUsuarioAsync("lector", AuxiliarRoles.Usuario);
        await WithUnitOfWorkAsync(async () =>
        {
            var membresias = GetRequiredService<MembresiasDeOrganizacion>();
            await membresias.AgregarAsync(_cliente, Usuario.Id, RolEnOrganizacion.Miembro);
            await membresias.AgregarAsync(_cliente, _lector.Id, RolEnOrganizacion.Lector);
        });
    }

    private static EnviarMensajeDto Mensaje(string texto) => new() { Texto = texto };

    [Fact]
    public async Task El_cliente_platica_y_el_asistente_guarda_lo_que_le_dice_en_el_perfil()
    {
        _modelo.UsarHerramienta(HerramientasDelAsistente.ConsultarPerfil, new { });
        _modelo.UsarHerramienta(HerramientasDelAsistente.GuardarDato, new { campo = CamposDelPerfil.Giro, valor = "Panadería" });
        _modelo.Contestar("¡Listo! Anoté que tu negocio es una panadería. ¿Emites facturas?");

        var conversacion = await ComoAsync(Usuario, () => _asistente.EnviarAsync(_cliente, Mensaje("Tengo una panadería")));

        conversacion.NombreDelCliente.ShouldBe("Panadería Lupita");
        conversacion.EsDelDespacho.ShouldBeFalse();
        conversacion.Mensajes.Select(m => m.Rol).ShouldBe([RolDelMensaje.Usuario, RolDelMensaje.Asistente]);
        conversacion.Mensajes[1].Texto.ShouldStartWith("¡Listo!");
        conversacion.Mensajes[1].Acciones.ShouldBe(["Guardó: Giro o a qué se dedica"], ignoreOrder: true, customMessage: "la acción se ve en la conversación");

        var perfil = await ComoAsync(Usuario, () => _perfil.GetAsync(_cliente));
        var giro = perfil.Campos.Single(c => c.Clave == CamposDelPerfil.Giro);
        giro.Valor.ShouldBe("Panadería");
        giro.Origen.ShouldBe(OrigenDelDato.RespondidoPorElCliente);
        giro.Confirmado.ShouldBeTrue();

        // Tres llamadas: la última ya recibe los dos resultados de herramientas, en orden.
        _modelo.Solicitudes.Count.ShouldBe(3);
        var ultima = _modelo.Solicitudes[2];
        ultima.Turnos.Count.ShouldBe(5);
        ultima.Turnos[0].Rol.ShouldBe(RolDelTurno.Usuario);
        var resultado = ultima.Turnos[4].Bloques.Single().ShouldBeOfType<BloqueDeResultadoDeHerramienta>();
        resultado.EsError.ShouldBeFalse();
        resultado.Contenido.ShouldContain("Panadería");
        ultima.Instrucciones.ShouldContain("Panadería Lupita");
    }

    [Fact]
    public async Task Lo_que_el_cliente_cuenta_de_su_negocio_lo_lee_el_asistente_y_solo_lo_cambia_quien_puede()
    {
        var acerca = GetRequiredService<MiNegocio.IAcercaDelNegocioAppService>();
        var guardado = await ComoAsync(Usuario, () => acerca.GuardarAsync(_cliente,
            new MiNegocio.GuardarAcercaDelNegocioDto { Texto = "  Vendemos pan dulce al público, casi todo en efectivo.  " }));
        guardado.Texto.ShouldBe("Vendemos pan dulce al público, casi todo en efectivo.");
        guardado.PuedeEditar.ShouldBeTrue();
        guardado.ActualizadoUtc.ShouldNotBeNull();

        // El lector lo ve pero no lo cambia; lo ajeno no existe.
        var leido = await ComoAsync(_lector, () => acerca.GetAsync(_cliente));
        leido.Texto.ShouldStartWith("Vendemos pan dulce");
        leido.PuedeEditar.ShouldBeFalse();
        await Should.ThrowAsync<Exception>(() => ComoAsync(_lector, () =>
            acerca.GuardarAsync(_cliente, new MiNegocio.GuardarAcercaDelNegocioDto { Texto = "otra cosa" })));
        await Should.ThrowAsync<EntityNotFoundException>(() => ComoAsync(Usuario, () => acerca.GetAsync(_otroCliente)));

        // En la plática del cliente va en las instrucciones; en la cartera, en consultar_perfil.
        _modelo.Contestar("Va.");
        await ComoAsync(Usuario, () => _asistente.EnviarAsync(_cliente, Mensaje("¿Me conviene aceptar tarjeta?")));
        _modelo.Solicitudes.Single().Instrucciones.ShouldContain("Vendemos pan dulce al público");

        _modelo.Reiniciar();
        _modelo.UsarHerramienta(HerramientasDelAsistente.ConsultarPerfil, new { cliente = _cliente.ToString() });
        _modelo.Contestar("Listo.");
        await ComoAsync(Administrador, () => _asistente.EnviarAsync(Guid.Empty, Mensaje("¿A qué se dedica Lupita?")));
        var perfil = _modelo.Solicitudes[1].Turnos.Last().Bloques.Single().ShouldBeOfType<BloqueDeResultadoDeHerramienta>();
        perfil.EsError.ShouldBeFalse();
        perfil.Contenido.ShouldContain("Vendemos pan dulce");

        // Vacío lo borra y el asistente deja de tenerlo.
        (await ComoAsync(Usuario, () => acerca.GuardarAsync(_cliente, new MiNegocio.GuardarAcercaDelNegocioDto { Texto = " " }))).Texto.ShouldBe("");
        _modelo.Reiniciar();
        _modelo.Contestar("Va.");
        await ComoAsync(Usuario, () => _asistente.EnviarAsync(_cliente, Mensaje("hola")));
        _modelo.Solicitudes.Single().Instrucciones.ShouldNotContain("Vendemos pan dulce");
    }

    [Fact]
    public async Task Lo_que_cuenta_por_tema_se_guarda_lo_nuevo_se_revisa_y_el_asistente_lo_lee()
    {
        var cosas = GetRequiredService<MiNegocio.ILoQueCuentaAppService>();
        var proveedor = await ComoAsync(Usuario, () => cosas.GuardarAsync(_cliente, new MiNegocio.GuardarCosaQueCuentaDto
        {
            Tema = "proveedores", Titulo = "Harinera del Centro", Rfc = "hce010101ab1", Texto = "Le compramos harina cada semana, a 15 días.",
        }));
        (proveedor.NombreDelTema, proveedor.Rfc, proveedor.EstadoDeRevision).ShouldBe(("Proveedores", "HCE010101AB1", "no_aplica"));

        // Sin números de cuenta ni CLABE; temas que no existen, no; lo ajeno no existe; el lector no cambia nada
        await Should.ThrowAsync<UserFriendlyException>(() => ComoAsync(Usuario, () => cosas.GuardarAsync(_cliente,
            new MiNegocio.GuardarCosaQueCuentaDto { Tema = "bancos", Titulo = "BBVA", Texto = "CLABE 012 180 00123456789 1" })));
        await Should.ThrowAsync<UserFriendlyException>(() => ComoAsync(Usuario, () => cosas.GuardarAsync(_cliente,
            new MiNegocio.GuardarCosaQueCuentaDto { Tema = "inventado", Titulo = "x" })));
        await Should.ThrowAsync<EntityNotFoundException>(() => ComoAsync(Usuario, () => cosas.GuardarAsync(_otroCliente,
            new MiNegocio.GuardarCosaQueCuentaDto { Id = proveedor.Id, Titulo = "y" })));
        await Should.ThrowAsync<Exception>(() => ComoAsync(_lector, () => cosas.QuitarAsync(_cliente, proveedor.Id)));

        // Una cuenta del catálogo y algo nuevo, que la IA revisa
        await ComoAsync(Usuario, () => cosas.GuardarAsync(_cliente, new MiNegocio.GuardarCosaQueCuentaDto { Tema = "cuenta:184", Titulo = "Depósito del local" }));
        var nueva = await ComoAsync(Usuario, () => cosas.GuardarAsync(_cliente, new MiNegocio.GuardarCosaQueCuentaDto
        {
            Tema = "nuevo", Titulo = "Tanda con vecinos", Texto = "Cada quincena pongo 2,000 en una tanda.",
        }));
        nueva.EstadoDeRevision.ShouldBe("pendiente");
        _modelo.Contestar("```json\n{\"que_es\":\"Un ahorro informal: lo que aporta es un derecho a cobrar.\",\"estado_financiero\":\"Estado de situación financiera\","
            + "\"seccion\":\"Activo a corto plazo\",\"cuenta\":\"107\",\"como_conciliar\":\"Retiros quincenales sin factura; pedir una nota de quién organiza la tanda.\"}\n```");
        (await GetRequiredService<MiNegocio.RevisorDeLoQueCuenta>().ProcesarAsync()).ShouldBe(1);
        var lista = await ComoAsync(_lector, () => cosas.GetAsync(_cliente));
        lista.PuedeEditar.ShouldBeFalse();
        lista.Cosas.Count.ShouldBe(3);
        var revisada = lista.Cosas.Single(c => c.EsNueva);
        (revisada.EstadoDeRevision, revisada.Cuenta).ShouldBe(("revisada", "107"));
        revisada.Clasificacion.ShouldBe("Estado de situación financiera · Activo a corto plazo · 107 Deudores diversos");
        revisada.Revision!.ShouldContain("Al conciliar: Retiros quincenales");

        // El asistente lo tiene en sus instrucciones
        _modelo.Reiniciar();
        _modelo.Contestar("Va.");
        await ComoAsync(Usuario, () => _asistente.EnviarAsync(_cliente, Mensaje("¿Cómo registro la tanda?")));
        var instrucciones = _modelo.Solicitudes.Single().Instrucciones;
        instrucciones.ShouldContain("Harinera del Centro (RFC HCE010101AB1): Le compramos harina cada semana");
        instrucciones.ShouldContain("Tanda con vecinos");
        instrucciones.ShouldContain("Revisión: Estado de situación financiera");

        // Quitarlo
        await ComoAsync(Usuario, () => cosas.QuitarAsync(_cliente, proveedor.Id));
        (await ComoAsync(Usuario, () => cosas.GetAsync(_cliente))).Cosas.Count.ShouldBe(2);
        (await ComoAsync(Usuario, () => cosas.GetTemasAsync())).ShouldContain(g => g.Estado == "Estado de situación financiera" && g.Seccion == "Pasivo"
            && g.Temas.Any(t => t.Clave == "acreedores"));
    }

    [Fact]
    public async Task El_proveedor_que_cuenta_se_encuentra_en_sus_facturas_aunque_el_nombre_no_sea_exacto()
    {
        var renglones = GetRequiredService<IRepository<Proveedores.RenglonDeCfdi, Guid>>();
        async Task FacturaAsync(string emisorRfc, string emisorNombre, decimal importe)
        {
            var c = new Proveedores.RenglonesDelCfdi.Cabecera(Guid.NewGuid().ToString(), new DateOnly(2026, 11, 3), "I", emisorRfc, emisorNombre,
                "PLU010101AB1", "MXN", 1);
            await WithUnitOfWorkAsync(() => renglones.InsertAsync(new Proveedores.RenglonDeCfdi(Guid.NewGuid(), _cliente, Guid.NewGuid(), c,
                new Proveedores.RenglonesDelCfdi.Concepto("10171701", "H87", "Pieza", "Flor", 1, importe, importe, 0)), autoSave: true));
        }

        await FacturaAsync("ALC010101AB1", "LOS ALCATRACES SA DE CV", 1000);
        await FacturaAsync("ALC010101AB1", "LOS ALCATRACES SA DE CV", 500);
        await FacturaAsync("HDC010101AB1", "HARINERA DEL CENTRO SA DE CV", 800);
        await FacturaAsync("HLE010101AB1", "HARINERA LA ESPIGA SA DE CV", 300);

        var cosas = GetRequiredService<MiNegocio.ILoQueCuentaAppService>();
        var alcatraces = await ComoAsync(Usuario, () => cosas.GuardarAsync(_cliente, new MiNegocio.GuardarCosaQueCuentaDto
            { Tema = "proveedores", Titulo = "Alcatrases", Texto = "Flores para el local." }));
        alcatraces.Identificado.ShouldNotBeNull();
        (alcatraces.Identificado.Rfc, alcatraces.Identificado.Facturas, alcatraces.Identificado.Total).ShouldBe(("ALC010101AB1", 2, 1500m));
        alcatraces.Candidatos.ShouldBeEmpty();

        // Dos harineras: no se adivina, se pregunta; al darle el RFC queda identificado
        var harinera = await ComoAsync(Usuario, () => cosas.GuardarAsync(_cliente, new MiNegocio.GuardarCosaQueCuentaDto { Tema = "proveedores", Titulo = "Harinera" }));
        harinera.Identificado.ShouldBeNull();
        harinera.Candidatos.Select(c => c.Rfc).ShouldBe(["HDC010101AB1", "HLE010101AB1"], ignoreOrder: true);
        var elegida = await ComoAsync(Usuario, () => cosas.GuardarAsync(_cliente, new MiNegocio.GuardarCosaQueCuentaDto { Id = harinera.Id, Titulo = "Harinera", Rfc = "HLE010101AB1" }));
        elegida.Identificado!.Nombre.ShouldBe("HARINERA LA ESPIGA SA DE CV");

        // El asistente sabe de quién se trata
        _modelo.Contestar("Va.");
        await ComoAsync(Usuario, () => _asistente.EnviarAsync(_cliente, Mensaje("¿Cuánto le compré a Alcatraces?")));
        _modelo.Solicitudes.Single().Instrucciones.ShouldContain("Alcatrases (en sus facturas: LOS ALCATRACES SA DE CV, RFC ALC010101AB1, 2 factura(s))");
    }

    [Fact]
    public async Task El_asistente_anota_en_mi_negocio_lo_nuevo_y_si_dice_que_es_sin_fines_de_lucro_cambian_los_estados()
    {
        var acerca = GetRequiredService<MiNegocio.IAcercaDelNegocioAppService>();
        var negocio = GetRequiredService<MiNegocio.IMiNegocioAppService>();
        await ComoAsync(Usuario, () => acerca.GuardarAsync(_cliente, new MiNegocio.GuardarAcercaDelNegocioDto { Texto = "Damos pan a comedores." }));
        (await ComoAsync(Usuario, () => negocio.GetTipoDeEntidadAsync(_cliente))).EsNoLucrativa.ShouldBeFalse();

        _modelo.UsarHerramienta(HerramientasDelAsistente.AnotarDelNegocio, new { agregar = "Es una asociación civil sin fines de lucro." });
        _modelo.Contestar("Anotado en «Mi negocio».");
        var conversacion = await ComoAsync(Usuario, () => _asistente.EnviarAsync(_cliente, Mensaje("Por cierto, somos A.C. sin fines de lucro")));

        conversacion.Mensajes.Last().Acciones.ShouldContain("Anotó en «Mi negocio» lo que contaste");
        (await ComoAsync(Usuario, () => acerca.GetAsync(_cliente))).Texto.ShouldBe("Damos pan a comedores.\nEs una asociación civil sin fines de lucro.");
        var tipo = await ComoAsync(Usuario, () => negocio.GetTipoDeEntidadAsync(_cliente));
        tipo.EsNoLucrativa.ShouldBeTrue();
        tipo.Porque.ShouldContain("Mi negocio");

        // El lector no recibe la herramienta.
        _modelo.Reiniciar();
        _modelo.Contestar("Va.");
        await ComoAsync(_lector, () => _asistente.EnviarAsync(_cliente, Mensaje("hola")));
        _modelo.Solicitudes.Single().Herramientas.Select(h => h.Nombre).ShouldNotContain(HerramientasDelAsistente.AnotarDelNegocio);
    }

    [Fact]
    public async Task Un_dato_invalido_vuelve_al_modelo_como_error_y_no_se_guarda()
    {
        _modelo.UsarHerramienta(HerramientasDelAsistente.GuardarDato, new { campo = CamposDelPerfil.CodigoPostal, valor = "123" });
        _modelo.Contestar("Ese código postal no parece completo, ¿me lo repites?");

        var conversacion = await ComoAsync(Usuario, () => _asistente.EnviarAsync(_cliente, Mensaje("mi CP es 123")));

        conversacion.Mensajes.Last().Texto.ShouldContain("código postal");
        var resultado = _modelo.Solicitudes[1].Turnos.Last().Bloques.Single().ShouldBeOfType<BloqueDeResultadoDeHerramienta>();
        resultado.EsError.ShouldBeTrue();
        resultado.Contenido.ShouldContain("DatoDelPerfilInvalido");

        var perfil = await ComoAsync(Usuario, () => _perfil.GetAsync(_cliente));
        perfil.Campos.Single(c => c.Clave == CamposDelPerfil.CodigoPostal).Valor.ShouldBeNull();
    }

    [Fact]
    public async Task Un_lector_solo_consulta_el_modelo_ni_siquiera_recibe_las_herramientas_de_guardar()
    {
        _modelo.Contestar("Tu perfil está casi completo.");

        await ComoAsync(_lector, () => _asistente.EnviarAsync(_cliente, Mensaje("¿Cómo voy?")));

        var nombres = _modelo.Solicitudes.Single().Herramientas.Select(h => h.Nombre).ToList();
        nombres.ShouldContain(HerramientasDelAsistente.ConsultarPerfil);
        nombres.ShouldNotContain(HerramientasDelAsistente.GuardarDato);
        nombres.ShouldNotContain(HerramientasDelAsistente.ConfirmarDato);

        // Y aunque el modelo la pidiera, el servicio del perfil la rechaza: vuelve al modelo como error
        // (la conversación sigue) y no se guarda nada.
        _modelo.Reiniciar();
        _modelo.UsarHerramienta(HerramientasDelAsistente.GuardarDato, new { campo = CamposDelPerfil.Giro, valor = "Otro" });
        _modelo.Contestar("No pude.");
        var conversacion = await ComoAsync(_lector, () => _asistente.EnviarAsync(_cliente, Mensaje("Cambia mi giro")));

        _modelo.Solicitudes[1].Turnos.Last().Bloques.Single().ShouldBeOfType<BloqueDeResultadoDeHerramienta>().EsError.ShouldBeTrue();
        conversacion.Mensajes.Last().Acciones.ShouldBeEmpty();
        var perfil = await ComoAsync(Usuario, () => _perfil.GetAsync(_cliente));
        perfil.Campos.Single(c => c.Clave == CamposDelPerfil.Giro).Valor.ShouldBeNull();
    }

    [Fact]
    public async Task Con_el_chat_apagado_no_se_llama_al_modelo()
    {
        var ajustes = GetRequiredService<ISettingManager>();
        await WithUnitOfWorkAsync(() => ajustes.SetGlobalAsync(AuxiliarContable.Settings.AuxiliarContableSettings.AsistenteHabilitado, "false"));
        try
        {
            var conversacion = await ComoAsync(Usuario, () => _asistente.GetAsync(_cliente));
            conversacion.Disponible.ShouldBeFalse();
            await Should.ThrowAsync<UserFriendlyException>(() => ComoAsync(Usuario, () => _asistente.EnviarAsync(_cliente, Mensaje("hola"))));
            _modelo.Solicitudes.ShouldBeEmpty();
        }
        finally
        {
            await WithUnitOfWorkAsync(() => ajustes.SetGlobalAsync(AuxiliarContable.Settings.AuxiliarContableSettings.AsistenteHabilitado, "true"));
        }
    }

    [Fact]
    public async Task Nadie_platica_sobre_un_cliente_que_no_es_suyo()
    {
        await Should.ThrowAsync<EntityNotFoundException>(() => ComoAsync(Usuario, () => _asistente.GetAsync(_otroCliente)));
        await Should.ThrowAsync<EntityNotFoundException>(() =>
            ComoAsync(Usuario, () => _asistente.EnviarAsync(_otroCliente, Mensaje("hola"))));
        _modelo.Solicitudes.ShouldBeEmpty();
    }

    [Fact]
    public async Task El_despacho_platica_sobre_cualquier_cliente_y_lo_que_guarda_queda_como_del_despacho()
    {
        _modelo.UsarHerramienta(HerramientasDelAsistente.GuardarDato, new { campo = CamposDelPerfil.TieneTrabajadores, valor = "si" });
        _modelo.Contestar("Anotado.");

        var conversacion = await ComoAsync(Administrador, () => _asistente.EnviarAsync(_otroCliente, Mensaje("Tiene 3 empleados")));

        conversacion.EsDelDespacho.ShouldBeTrue();
        _modelo.Solicitudes[0].Instrucciones.ShouldContain("EQUIPO del despacho");
        var perfil = await ComoAsync(Administrador, () => _perfil.GetAsync(_otroCliente));
        perfil.Campos.Single(c => c.Clave == CamposDelPerfil.TieneTrabajadores).Origen.ShouldBe(OrigenDelDato.CapturadoPorElDespacho);
    }

    [Fact]
    public async Task La_conversacion_sigue_y_cada_persona_tiene_la_suya()
    {
        _modelo.Contestar("Hola, ¿en qué te ayudo?");
        _modelo.Contestar("Claro.");
        await ComoAsync(Usuario, () => _asistente.EnviarAsync(_cliente, Mensaje("Hola")));
        var segunda = await ComoAsync(Usuario, () => _asistente.EnviarAsync(_cliente, Mensaje("¿Me ayudas?")));

        segunda.Mensajes.Count.ShouldBe(4);
        _modelo.Solicitudes[1].Turnos.Count.ShouldBe(3, "el modelo recibe el historial");

        // El despacho, en el mismo cliente, empieza la suya.
        (await ComoAsync(Administrador, () => _asistente.GetAsync(_cliente))).Mensajes.ShouldBeEmpty();

        // Empezar de nuevo deja la conversación vacía, pero no toca el perfil.
        (await ComoAsync(Usuario, () => _asistente.EmpezarDeNuevoAsync(_cliente))).Mensajes.ShouldBeEmpty();
        (await ComoAsync(Usuario, () => _asistente.GetAsync(_cliente))).Mensajes.ShouldBeEmpty();
    }

    [Fact]
    public async Task Si_el_modelo_falla_no_queda_nada_a_medias()
    {
        _modelo.Fallar(MotivoDeErrorDeIA.NoDisponible);

        var error = await Should.ThrowAsync<UserFriendlyException>(() =>
            ComoAsync(Usuario, () => _asistente.EnviarAsync(_cliente, Mensaje("Hola"))));

        error.Message.ShouldContain("saturado");
        (await ComoAsync(Usuario, () => _asistente.GetAsync(_cliente))).Mensajes.ShouldBeEmpty();
    }

    [Fact]
    public async Task Un_modelo_que_no_para_de_pedir_herramientas_se_corta()
    {
        for (var i = 0; i < ConversacionConsts.MaxVueltasDeHerramientas; i++)
        {
            _modelo.UsarHerramienta(HerramientasDelAsistente.ConsultarPerfil, new { });
        }

        var conversacion = await ComoAsync(Usuario, () => _asistente.EnviarAsync(_cliente, Mensaje("Hola")));

        _modelo.Solicitudes.Count.ShouldBe(ConversacionConsts.MaxVueltasDeHerramientas);
        conversacion.Mensajes.Last().Texto.ShouldContain("No pude terminar");
    }

    [Fact]
    public async Task El_asistente_busca_en_la_boveda_del_cliente_activo()
    {
        await ComoAsync(Usuario, () => _perfil.ResponderAsync(_cliente,
            new ResponderDatoDelPerfilDto { Campo = CamposDelPerfil.Rfc, Valor = "GODE561231GR8" }));
        await ComoAsync(Usuario, () => GetRequiredService<Boveda.IBovedaAppService>().SubirAsync(_cliente, Documentos.TipoDeDocumento.Otro,
            new Volo.Abp.Content.RemoteStreamContent(new System.IO.MemoryStream(System.Text.Encoding.UTF8.GetBytes(
                """<?xml version="1.0"?><cfdi:Comprobante xmlns:cfdi="http://www.sat.gob.mx/cfd/4"/>""")), "venta-pan.xml")));

        _modelo.UsarHerramienta(HerramientasDelAsistente.BuscarDocumentos, new { tipo = "cfdi", texto = "pan" });
        _modelo.UsarHerramienta(HerramientasDelAsistente.ResumenDeDocumentos, new { });
        _modelo.Contestar("Tienes una factura de este mes.");

        await ComoAsync(Usuario, () => _asistente.EnviarAsync(_cliente, Mensaje("¿Qué facturas tengo?")));

        var busqueda = _modelo.Solicitudes[1].Turnos.Last().Bloques.Single().ShouldBeOfType<BloqueDeResultadoDeHerramienta>();
        busqueda.EsError.ShouldBeFalse();
        busqueda.Contenido.ShouldContain("\"total\":1");
        busqueda.Contenido.ShouldContain("venta-pan.xml");
        var resumen = _modelo.Solicitudes[2].Turnos.Last().Bloques.Single().ShouldBeOfType<BloqueDeResultadoDeHerramienta>();
        resumen.Contenido.ShouldContain("\"cantidad\":1");
    }

    [Fact]
    public async Task Sin_modelo_configurado_lo_dice_sin_guardar_el_mensaje()
    {
        _modelo.EstaConfigurado = false;

        (await ComoAsync(Usuario, () => _asistente.GetAsync(_cliente))).Disponible.ShouldBeFalse();
        await Should.ThrowAsync<UserFriendlyException>(() => ComoAsync(Usuario, () => _asistente.EnviarAsync(_cliente, Mensaje("Hola"))));
        var mensajes = await WithUnitOfWorkAsync(() => GetRequiredService<IRepository<MensajeDeConversacion, Guid>>().GetCountAsync());
        mensajes.ShouldBe(0);
    }

    [Fact]
    public async Task El_despacho_invita_desde_el_chat_a_alguien_del_cliente_activo()
    {
        _modelo.UsarHerramienta(HerramientasDelAsistente.InvitarPersona, new { email = "lupita@panaderia.mx", papel = "dueño" });
        _modelo.Contestar("Listo, le llegará un correo a lupita@panaderia.mx.");

        var conversacion = await ComoAsync(Administrador, () => _asistente.EnviarAsync(_cliente, Mensaje("Sí, invítala como dueña")));

        _modelo.Solicitudes[0].Herramientas.Select(h => h.Nombre).ShouldContain(HerramientasDelAsistente.InvitarPersona);
        var invitacion = await WithUnitOfWorkAsync(() =>
            GetRequiredService<IRepository<AuxiliarContable.Invitaciones.Invitacion, Guid>>().SingleAsync(i => i.Email == "lupita@panaderia.mx"));
        invitacion.OrganizacionId.ShouldBe(_cliente);
        invitacion.RolEnOrganizacion.ShouldBe(RolEnOrganizacion.Administrador);
        conversacion.Mensajes.Last().Acciones.ShouldBe(["Invitó a lupita@panaderia.mx"]);
    }

    [Fact]
    public async Task Un_cliente_no_recibe_la_herramienta_de_invitar()
    {
        _modelo.Contestar("Hola.");

        await ComoAsync(Usuario, () => _asistente.EnviarAsync(_cliente, Mensaje("hola")));

        _modelo.Solicitudes[0].Herramientas.Select(h => h.Nombre).ShouldNotContain(HerramientasDelAsistente.InvitarPersona);
    }

    [Fact]
    public async Task El_despacho_administra_a_las_personas_del_cliente_platicando()
    {
        _modelo.UsarHerramienta(HerramientasDelAsistente.PersonasDelCliente, new { });
        _modelo.UsarHerramienta(HerramientasDelAsistente.CambiarPapel, new { userId = _lector.Id, papel = "miembro" });
        _modelo.UsarHerramienta(HerramientasDelAsistente.QuitarPersona, new { userId = Usuario.Id });
        _modelo.Contestar("Listo.");

        var conversacion = await ComoAsync(Administrador, () => _asistente.EnviarAsync(_cliente, Mensaje("Sube al lector a miembro y quita al otro")));

        _modelo.Solicitudes[1].Turnos.Last().Bloques.Single().ShouldBeOfType<BloqueDeResultadoDeHerramienta>().Contenido.ShouldContain("lector");
        var detalle = await ComoAsync(Administrador, () => GetRequiredService<IOrganizacionAppService>().GetAsync(_cliente));
        detalle.ListaDeMiembros.ShouldHaveSingleItem().UserId.ShouldBe(_lector.Id);
        detalle.ListaDeMiembros.Single().Rol.ShouldBe(RolEnOrganizacion.Miembro);
        conversacion.Mensajes.Last().Acciones.ShouldBe(["Cambió el papel de una persona", "Quitó el acceso a una persona"]);
    }

    [Fact]
    public async Task Un_cliente_no_administra_personas_desde_el_chat()
    {
        _modelo.Contestar("Hola.");

        await ComoAsync(Usuario, () => _asistente.EnviarAsync(_cliente, Mensaje("hola")));

        var nombres = _modelo.Solicitudes[0].Herramientas.Select(h => h.Nombre).ToList();
        nombres.ShouldNotContain(HerramientasDelAsistente.PersonasDelCliente);
        nombres.ShouldNotContain(HerramientasDelAsistente.QuitarPersona);
    }

    [Fact]
    public async Task Arma_el_archivo_que_le_piden_y_solo_lo_baja_quien_platico()
    {
        static string Tabla(string antes) => string.Join('\n', antes, "", "| Concepto | Importe |", "|---|---|", "| Luz | $1,200.00 |");

        _modelo.UsarHerramienta(HerramientasDelAsistente.GenerarArchivo, new
        {
            formato = "excel",
            nombre = "Gastos de octubre",
            contenido = Tabla("# Gastos"),
        });
        _modelo.Contestar(Tabla("Listo, abajo está el botón."));

        var conversacion = await ComoAsync(Usuario, () => _asistente.EnviarAsync(_cliente, Mensaje("Pásame mis gastos en Excel")));

        var respuesta = conversacion.Mensajes.Last();
        respuesta.TieneTabla.ShouldBeTrue();
        var archivo = respuesta.Archivos.ShouldHaveSingleItem();
        archivo.Nombre.ShouldBe("Gastos de octubre.xlsx");

        var excel = await ComoAsync(Usuario, () => _asistente.GetArchivoAsync(archivo.MensajeId, archivo.Uso, null));
        excel.FileName.ShouldBe("Gastos de octubre.xlsx");
        excel.ContentType.ShouldContain("spreadsheetml");
        var pdf = await ComoAsync(Usuario, () => _asistente.GetArchivoAsync(respuesta.Id, null, "pdf"));
        pdf.ContentType.ShouldBe("application/pdf");

        // De la conversación de otra persona, no existe.
        await Should.ThrowAsync<EntityNotFoundException>(() =>
            ComoAsync(_lector, () => _asistente.GetArchivoAsync(respuesta.Id, null, "pdf")));
    }

    [Fact]
    public async Task Contesta_el_impuesto_sobre_nominas_de_cualquier_estado()
    {
        _modelo.UsarHerramienta(HerramientasDelAsistente.ImpuestosEstatales, new { estado = "Morelos", anio = 2026 });
        _modelo.UsarHerramienta(HerramientasDelAsistente.ImpuestosEstatales, new { estado = "Narnia" });
        _modelo.Contestar("En Morelos el ISN es de 3 %.");

        var conversacion = await ComoAsync(Usuario, () => _asistente.EnviarAsync(_cliente, Mensaje("¿Cuánto es el ISN en Morelos?")));

        conversacion.Mensajes.Last().Acciones.ShouldContain("Consultó los impuestos del estado");
        var morelos = _modelo.Solicitudes[1].Turnos.Last().Bloques.Single().ShouldBeOfType<BloqueDeResultadoDeHerramienta>();
        morelos.EsError.ShouldBeFalse();
        morelos.Contenido.ShouldContain("58 BIS-4");
        var narnia = _modelo.Solicitudes[2].Turnos.Last().Bloques.Single().ShouldBeOfType<BloqueDeResultadoDeHerramienta>();
        narnia.EsError.ShouldBeTrue();
        narnia.Contenido.ShouldContain("No reconozco");
    }

    [Fact]
    public async Task Proyecta_la_nomina_con_la_calculadora_y_el_boton_excel_baja_el_de_formulas()
    {
        var motor = (MotorFiscalDePrueba)GetRequiredService<AuxiliarContable.MotorFiscal.IMotorFiscal>();
        motor.Reiniciar();
        _modelo.UsarHerramienta(HerramientasDelAsistente.ProyectarNomina,
            new { anio = 2027, estado = "Morelos", ingresos_anuales = 5000000, grupos = new[] { new { cuantos = 5, minimo = true } } });
        _modelo.UsarHerramienta(HerramientasDelAsistente.GenerarArchivo, new
        {
            formato = "excel",
            nombre = "Proyección 2027",
            contenido = "# Proyección 2027\n\n| Concepto | Importe |\n|---|---:|\n| Nómina | $792,660.20 |",
            calculo = new
            {
                resumen = new[] { new { concepto = "Costo de la nómina", @ref = "costo" } },
                hojas = new[] { new { nombre = "Nómina", renglones = new object[] { new { id = "costo", concepto = "Costo", valor = 792660.2 } } } },
            },
        });
        _modelo.Contestar("| Concepto | Importe |\n|---|---:|\n| Nómina | $792,660.20 |");

        var conversacion = await ComoAsync(Usuario, () => _asistente.EnviarAsync(_cliente, Mensaje("¿Cuánto me cuestan 5 trabajadores de salario mínimo en 2027?")));

        // A la calculadora va la plantilla tal cual, y al modelo le llega sin los doce meses (no los pidió).
        motor.ProyeccionesPedidas.ShouldHaveSingleItem().ShouldContain("\"minimo\":true");
        conversacion.Mensajes.Last().Acciones.ShouldContain("Calculó la nómina con la calculadora del sistema");
        var resultado = _modelo.Solicitudes[1].Turnos.Last().Bloques.Single().ShouldBeOfType<BloqueDeResultadoDeHerramienta>();
        resultado.EsError.ShouldBeFalse();
        resultado.Contenido.ShouldContain("792660.2");
        resultado.Contenido.ShouldNotContain("\"meses\"");

        // El botón Excel de la respuesta baja el libro con fórmulas que armó el asistente, no la copia de la tabla.
        var respuesta = conversacion.Mensajes.Last();
        var excel = await ComoAsync(Usuario, () => _asistente.GetArchivoAsync(respuesta.Id, null, "excel"));
        using var libro = new ClosedXML.Excel.XLWorkbook(excel.GetStream());
        libro.Worksheets.Select(w => w.Name).ShouldBe(["Resumen", "Nómina"]);
    }

    [Fact]
    public async Task Si_el_aviso_del_Excel_fue_un_falso_positivo_no_se_ve_nada_de_mas()
    {
        const string Tabla = "**Así quedan.**\n\n| Concepto | Operación | Importe |\n|---|---|---:|\n| Plafón | 61 × 61 | 1 |\n| Tablaroca | 122 × 244 | 1 |";
        _modelo.Contestar(Tabla);
        _modelo.Contestar(ExcelDelCalculo.SinCalculo);

        var conversacion = await ComoAsync(Usuario, () => _asistente.EnviarAsync(_cliente, Mensaje("¿Qué clave uso para plafón y tablaroca?")));

        _modelo.Solicitudes.Count.ShouldBe(2);
        conversacion.Mensajes.Where(m => m.Rol == RolDelMensaje.Asistente && !string.IsNullOrEmpty(m.Texto))
            .ShouldHaveSingleItem().Texto.ShouldBe(Tabla);
    }

    [Fact]
    public async Task Un_calculo_sin_su_Excel_se_le_pide_y_el_boton_baja_el_libro_con_formulas()
    {
        const string Calculo = "**La retención es de $150.53.**\n\n| Concepto | Operación | Importe |\n|---|---|---:|\n" +
                               "| Base del mes | 320.21 × 30 días | 9,606.30 |\n| Excedente | 9,606.30 − 7,168.52 | 2,437.78 |\n" +
                               "| ISR a retener | 686.18 − 535.65 | 150.53 |";
        _modelo.Contestar(Calculo);
        _modelo.UsarHerramienta(HerramientasDelAsistente.GenerarArchivo, new
        {
            formato = "excel",
            nombre = "Retención noviembre",
            contenido = "# Retención",
            calculo = new
            {
                resumen = new[] { new { concepto = "Base del mes", @ref = "base" } },
                hojas = new[]
                {
                    new
                    {
                        nombre = "ISR",
                        renglones = new object[]
                        {
                            new { id = "sd", concepto = "Salario diario", valor = 320.21 },
                            new { id = "dias", concepto = "Días", valor = 30 },
                            new { id = "base", concepto = "Base del mes", formula = "sd * dias" },
                        },
                    },
                },
            },
        });
        _modelo.Contestar("Te dejé abajo el Excel con fórmulas: si cambias los datos amarillos, todo se recalcula.");

        var conversacion = await ComoAsync(Usuario, () => _asistente.EnviarAsync(_cliente, Mensaje("Calcula la retención de noviembre")));

        _modelo.Solicitudes.Count.ShouldBe(3);
        _modelo.Solicitudes[1].Turnos.Last().Bloques.Single().ShouldBeOfType<BloqueDeTexto>().Texto
            .ShouldBe(ExcelDelCalculo.Aviso);
        var visibles = conversacion.Mensajes.Where(m => m.Rol == RolDelMensaje.Asistente).ToList();
        visibles.Count.ShouldBe(2, "el cálculo y la línea del Excel");
        visibles[0].Texto.ShouldBe(Calculo);
        visibles[1].Archivos.ShouldHaveSingleItem().Nombre.ShouldContain("Retención");
        visibles[0].NombreDelArchivo.ShouldBe("Retención noviembre", "el Excel y el PDF se bajan con el nombre del cálculo");

        // El botón Excel bajo el cálculo baja el libro formulado aunque se armó después de esa respuesta.
        var excel = await ComoAsync(Usuario, () => _asistente.GetArchivoAsync(visibles[0].Id, null, "excel"));
        using var libro = new ClosedXML.Excel.XLWorkbook(excel.GetStream());
        var celda = libro.Worksheet("ISR").CellsUsed().Single(c => c.HasFormula);
        celda.FormulaA1.ShouldContain("*");
        celda.GetDouble().ShouldBe(9606.3, 0.001);
        libro.Worksheet(1).Cell(1, 1).GetString().ShouldBe("Retención noviembre");

        // Una respuesta sin cálculo no pide nada.
        _modelo.Reiniciar();
        _modelo.Contestar("| Cliente | RFC |\n|---|---|\n| Panadería | XAXX010101000 |");
        await ComoAsync(Usuario, () => _asistente.EnviarAsync(_cliente, Mensaje("¿Qué clientes tengo?")));
        _modelo.Solicitudes.Count.ShouldBe(1);
        var lista = (await ComoAsync(Usuario, () => _asistente.GetAsync(_cliente))).Mensajes.Last();
        lista.NombreDelArchivo.ShouldBe("Qué clientes tengo");
        var copia = await ComoAsync(Usuario, () => _asistente.GetArchivoAsync(lista.Id, null, "excel"));
        copia.FileName.ShouldBe("Qué clientes tengo.xlsx");
    }
}
