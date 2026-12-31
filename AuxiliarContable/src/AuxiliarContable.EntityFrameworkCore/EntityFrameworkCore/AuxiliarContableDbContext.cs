using AuxiliarContable.Conversaciones;
using AuxiliarContable.Documentos;
using AuxiliarContable.PerfilesFiscales;
using AuxiliarContable.Organizaciones;
using AuxiliarContable.ApiKeys;
using AuxiliarContable.Invitaciones;
using AuxiliarContable.Jobs;
using AuxiliarContable.Monitoring;
using AuxiliarContable.Notifications;
using AuxiliarContable.Security;
using AuxiliarContable.Telegram;
using Microsoft.EntityFrameworkCore;
using Volo.Abp.AuditLogging.EntityFrameworkCore;
using Volo.Abp.BackgroundJobs.EntityFrameworkCore;
using Volo.Abp.BlobStoring.Database.EntityFrameworkCore;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.EntityFrameworkCore;
using Volo.Abp.EntityFrameworkCore.Modeling;
using Volo.Abp.FeatureManagement.EntityFrameworkCore;
using Volo.Abp.Identity;
using Volo.Abp.Identity.EntityFrameworkCore;
using Volo.Abp.PermissionManagement.EntityFrameworkCore;
using Volo.Abp.SettingManagement.EntityFrameworkCore;
using Volo.Abp.OpenIddict.EntityFrameworkCore;
using Volo.Abp.TenantManagement;
using Volo.Abp.TenantManagement.EntityFrameworkCore;

namespace AuxiliarContable.EntityFrameworkCore;

[ReplaceDbContext(typeof(IIdentityDbContext))]
[ReplaceDbContext(typeof(ITenantManagementDbContext))]
[ConnectionStringName("Default")]
public class AuxiliarContableDbContext :
    AbpDbContext<AuxiliarContableDbContext>,
    ITenantManagementDbContext,
    IIdentityDbContext
{
    /* Add DbSet properties for your Aggregate Roots / Entities here. */

    public DbSet<Organizacion> Organizaciones { get; set; }

    public DbSet<Invitacion> Invitaciones { get; set; }

    public DbSet<ServerMetric> ServerMetrics { get; set; }

    public DbSet<RateLimitEvent> RateLimitEvents { get; set; }

    public DbSet<BlockedIp> BlockedIps { get; set; }

    public DbSet<ApiKey> ApiKeys { get; set; }

    public DbSet<TelegramLink> TelegramLinks { get; set; }

    public DbSet<Privacidad.ConsentimientoDePrivacidad> ConsentimientosDePrivacidad { get; set; }

    public DbSet<Documento> Documentos { get; set; }
    public DbSet<Proveedores.RenglonDeCfdi> RenglonesDeCfdi { get; set; }

    public DbSet<PerfilFiscal> PerfilesFiscales { get; set; }

    public DbSet<Contabilidad.PeriodoContable> PeriodosContables { get; set; }
    public DbSet<Contabilidad.MesSinEntrega> MesesSinEntrega { get; set; }
    public DbSet<Contabilidad.ImpuestosDelMes> ImpuestosDeMeses { get; set; }
    public DbSet<Contabilidad.SolicitudDeDescargaMasiva> SolicitudesDeDescargaMasiva { get; set; }

    public DbSet<Contabilidad.ConciliacionBancaria> ConciliacionesBancarias { get; set; }

    public DbSet<MiNegocio.DeclaracionDeRentas> DeclaracionesDeRentas { get; set; }
    public DbSet<MiNegocio.TextoDeNota> TextosDeNotas { get; set; }
    public DbSet<MiNegocio.AcercaDelNegocio> AcercaDeLosNegocios { get; set; }
    public DbSet<MiNegocio.LoQueCuenta> LoQueCuentan { get; set; }
    public DbSet<MiNegocio.RestriccionesDelPatrimonio> RestriccionesDelPatrimonio { get; set; }
    public DbSet<Permisos.ExpedienteDePermisos> ExpedientesDePermisos { get; set; }
    public DbSet<MiNegocio.ClasificacionDeClientes> ClasificacionesDeClientes { get; set; }
    public DbSet<global::AuxiliarContable.Entes.Ente> Entes { get; set; }
    public DbSet<global::AuxiliarContable.Personal.Candidato> CandidatosDePersonal { get; set; }
    public DbSet<global::AuxiliarContable.Personal.Contrato> ContratosDelNegocio { get; set; }
    public DbSet<global::AuxiliarContable.Establecimientos.Establecimiento> Establecimientos { get; set; }

    public DbSet<Bancos.RevisionDeBanco> RevisionesDeBancos { get; set; }

    public DbSet<Contabilidad.PartidaPendiente> PartidasPendientes { get; set; }

    public DbSet<Contabilidad.MovimientoFueraDelBanco> MovimientosFueraDelBanco { get; set; }

    public DbSet<Contabilidad.EvidenciaDeOperacion> EvidenciasDeOperaciones { get; set; }

    public DbSet<Facturacion.SolicitudDeFactura> SolicitudesDeFactura { get; set; }

    public DbSet<Contabilidad.Operacion> Operaciones { get; set; }

    public DbSet<Contabilidad.PolizasDelMes> PolizasDeMeses { get; set; }

    public DbSet<Contabilidad.ContabilidadDelMes> ContabilidadesDeMeses { get; set; }
    public DbSet<Contabilidad.OperacionInterpretada> OperacionesInterpretadas { get; set; }
    public DbSet<Normativa.AnalisisNormativo> AnalisisNormativos { get; set; }
    public DbSet<LeyesDelCliente.LeyDelCliente> LeyesDeClientes { get; set; }
    public DbSet<Normativa.Dof.NotaDelDof> NotasDelDof { get; set; }
    public DbSet<LibrosContables.PolizaManual> PolizasManuales { get; set; }
    public DbSet<LeyesDelCliente.HallazgoDeLey> HallazgosDeLeyes { get; set; }
    public DbSet<LeyesDelCliente.PreguntaSobreLeyes> PreguntasSobreLeyes { get; set; }
    public DbSet<Contabilidad.ConciliacionIntegral> ConciliacionesIntegrales { get; set; }
    public DbSet<Nomina.Trabajador> Trabajadores { get; set; }
    public DbSet<Nomina.ClasificacionDeNomina> ClasificacionesDeNomina { get; set; }
    public DbSet<Nomina.PeriodoDeNomina> PeriodosDeNomina { get; set; }
    public DbSet<Nomina.MovimientoAfiliatorio> MovimientosAfiliatorios { get; set; }
    public DbSet<Nomina.ContratoEspecializado> ContratosEspecializados { get; set; }
    public DbSet<Nomina.CumplimientoRepse> CumplimientosRepse { get; set; }

    public DbSet<Concentrado.PagoDeObligacion> PagosDeObligaciones { get; set; }

    public DbSet<Contabilidad.SaldosDeApertura> SaldosDeAperturas { get; set; }

    public DbSet<Credenciales.CredencialesDelCliente> CredencialesDeClientes { get; set; }

    public DbSet<Credenciales.SelloDigital> SellosDigitales { get; set; }

    public DbSet<Concentrado.VistazoElegido> VistazosElegidos { get; set; }

    public DbSet<Credenciales.NipDeUsuario> NipsDeUsuarios { get; set; }

    public DbSet<Credenciales.UsoDeCredencial> UsosDeCredenciales { get; set; }

    public DbSet<DatoDelPerfil> DatosDePerfiles { get; set; }

    public DbSet<Conversacion> Conversaciones { get; set; }

    public DbSet<MensajeDeConversacion> MensajesDeConversaciones { get; set; }

    public DbSet<Solicitud> Solicitudes { get; set; }

    // ⚠️ ESTOS DbSet NO SON DECORATIVOS. ABP aplica sus filtros globales (multi-tenancy y
    // soft delete) recorriendo las entidades que YA ESTAN en el modelo en el momento en que
    // se llama a base.OnModelCreating(), que aqui es la PRIMERA linea de OnModelCreating.
    // Una entidad registrada solo mas abajo con builder.Entity<X>() llega tarde a ese
    // recorrido y se queda SIN filtro: nada falla al compilar y las consultas devuelven las
    // filas de todos los tenants. Paso con Notificacion, y lo cazo un test de aislamiento.
    // Regla: toda entidad propia va tambien aqui.
    public DbSet<JobFailure> JobFailures { get; set; }

    public DbSet<Notificacion> Notifications { get; set; }

    public DbSet<NotificacionLeida> NotificationReads { get; set; }

    #region Entities from the modules

    /* Notice: We only implemented IIdentityProDbContext and ISaasDbContext
     * and replaced them for this DbContext. This allows you to perform JOIN
     * queries for the entities of these modules over the repositories easily. You
     * typically don't need that for other modules. But, if you need, you can
     * implement the DbContext interface of the needed module and use ReplaceDbContext
     * attribute just like IIdentityProDbContext and ISaasDbContext.
     *
     * More info: Replacing a DbContext of a module ensures that the related module
     * uses this DbContext on runtime. Otherwise, it will use its own DbContext class.
     */

    // Identity
    public DbSet<IdentityUser> Users { get; set; }
    public DbSet<IdentityRole> Roles { get; set; }
    public DbSet<IdentityClaimType> ClaimTypes { get; set; }
    public DbSet<OrganizationUnit> OrganizationUnits { get; set; }
    public DbSet<IdentitySecurityLog> SecurityLogs { get; set; }
    public DbSet<IdentityLinkUser> LinkUsers { get; set; }
    public DbSet<IdentityUserDelegation> UserDelegations { get; set; }
    public DbSet<IdentitySession> Sessions { get; set; }

    // Tenant Management
    public DbSet<Tenant> Tenants { get; set; }
    public DbSet<TenantConnectionString> TenantConnectionStrings { get; set; }

    #endregion

    public AuxiliarContableDbContext(DbContextOptions<AuxiliarContableDbContext> options)
        : base(options)
    {

    }

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        /* Include modules to your migration db context */

        builder.ConfigurePermissionManagement();
        builder.ConfigureSettingManagement();
        builder.ConfigureBackgroundJobs();
        builder.ConfigureAuditLogging();
        builder.ConfigureFeatureManagement();
        builder.ConfigureIdentity();
        builder.ConfigureOpenIddict();
        builder.ConfigureTenantManagement();
        builder.ConfigureBlobStoring();

        /* Configure your own tables/entities inside here */


        // Organizaciones — AppOrganizaciones, con sus miembros como hijas del
        // agregado (se guardan y se borran con él).
        builder.Entity<Organizacion>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "Organizaciones", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Nombre).IsRequired().HasMaxLength(OrganizacionConsts.MaxNombreLength);
            b.Property(x => x.Descripcion).HasMaxLength(OrganizacionConsts.MaxDescripcionLength);
            // Sin índice único: con el borrado lógico chocaría con una borrada del mismo
            // nombre. El servicio comprueba el nombre entre las vivas.
            b.HasIndex(x => x.Nombre);
            b.HasMany(x => x.Miembros).WithOne().HasForeignKey(x => x.OrganizacionId).IsRequired();
        });

        builder.Entity<OrganizacionMiembro>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "OrganizacionMiembros", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.HasKey(x => new { x.OrganizacionId, x.UserId });
            // «¿A qué organizaciones pertenezco?»: lo pregunta cada petición de un cliente.
            b.HasIndex(x => x.UserId);
        });

        // Invitaciones — tabla AppInvitaciones.
        builder.Entity<Invitacion>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "Invitaciones", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Email).IsRequired().HasMaxLength(InvitacionConsts.MaxEmailLength);
            b.Property(x => x.Rol).IsRequired().HasMaxLength(InvitacionConsts.MaxRolLength);
            b.Property(x => x.TokenHash).HasMaxLength(InvitacionConsts.TokenHashLength);
            // Abrir el enlace busca por hash. Único: dos invitaciones con el mismo enlace
            // serían un fallo del generador, y así revienta en vez de colarse.
            b.HasIndex(x => x.TokenHash).IsUnique();
            b.HasIndex(x => x.Email);
            b.HasIndex(x => x.CreationTime);
        });


        // Monitoreo — tabla AppServerMetrics. Sin ISoftDelete ni IMultiTenant (ver la
        // entidad), asi que ConfigureByConvention no anade filtros globales aqui.
        builder.Entity<ServerMetric>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "ServerMetrics", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.HealthStatus).IsRequired()
                .HasMaxLength(MonitoringConsts.MaxHealthStatusLength);
            // Todas las consultas filtran por rango de Timestamp y agrupan por el: sin
            // este indice, cada carga de la pagina seria un recorrido completo de la tabla.
            b.HasIndex(x => x.Timestamp);
        });

        // Rate limiting — tabla AppRateLimitEvents. Igual que ServerMetric: sin
        // ISoftDelete ni IMultiTenant, la purga por retencion tiene que borrar de verdad.
        builder.Entity<RateLimitEvent>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "RateLimitEvents", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.IpAddress).IsRequired()
                .HasMaxLength(MonitoringConsts.MaxIpAddressLength);
            b.Property(x => x.Endpoint).IsRequired()
                .HasMaxLength(MonitoringConsts.MaxEndpointLength);
            // El panel filtra y la purga borra por WindowStartUtc.
            b.HasIndex(x => x.WindowStartUtc);
        });

        // IPs vetadas a mano desde el panel — tabla AppBlockedIps. A diferencia de
        // RateLimitEvent, esta SI es auditada (quien bloqueo y cuando): vetar por error
        // deja fuera a una persona y hay que poder reconstruir que paso.
        builder.Entity<BlockedIp>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "BlockedIps", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.IpAddress).IsRequired()
                .HasMaxLength(SecurityConsts.MaxIpAddressLength);
            b.Property(x => x.Reason).IsRequired()
                .HasMaxLength(SecurityConsts.MaxBlockReasonLength);
            // UNICO: una IP se bloquea una vez. Sin esto, dos filas para la misma
            // direccion harian ambiguo cual caduca y cual manda.
            b.HasIndex(x => x.IpAddress).IsUnique();
        });

        // Claves de API — tabla AppApiKeys. Solo el HASH, nunca la clave.
        builder.Entity<ApiKey>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "ApiKeys", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Name).IsRequired().HasMaxLength(ApiKeyConsts.MaxNameLength);
            b.Property(x => x.KeyHash).IsRequired().HasMaxLength(ApiKeyConsts.HashLength);
            b.Property(x => x.Pista).IsRequired().HasMaxLength(ApiKeyConsts.PistaLength);
            // UNICO e indexado: es la consulta del camino de autenticacion, en cada
            // peticion que traiga clave. Y unico porque dos filas con el mismo hash serian
            // la misma clave autenticando como dos usuarios distintos.
            b.HasIndex(x => x.KeyHash).IsUnique();
            // El panel lista las del usuario actual.
            b.HasIndex(x => x.UserId);
        });

        // Vinculo de un usuario con su chat de Telegram.
        builder.Entity<TelegramLink>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "TelegramLinks", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.TokenHash).HasMaxLength(TelegramLinkConsts.HashLength);
            b.Property(x => x.TelegramUserName).HasMaxLength(64);
            // UNICO: un usuario tiene como mucho un vinculo. Sin esto, dos filas para el
            // mismo usuario harian ambiguo a que chat mandar su enlace de recuperacion.
            b.HasIndex(x => x.UserId).IsUnique();
            // La confirmacion busca por aqui, y ocurre en cada mensaje que recibe el bot.
            b.HasIndex(x => x.TokenHash);
        });

        // Documentos de los clientes — tabla AppDocumentos. El CONTENIDO no va aqui: va cifrado
        // al disco (AlmacenDeDocumentos). Aqui solo lo necesario para buscarlo y deduplicar.
        builder.Entity<Documento>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "Documentos", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.NombreOriginal).IsRequired().HasMaxLength(DocumentoConsts.MaxNombreLength);
            b.Property(x => x.Clase).HasMaxLength(30);
            b.Property(x => x.TipoMime).IsRequired().HasMaxLength(DocumentoConsts.MaxTipoMimeLength);
            b.Property(x => x.Sha256).IsRequired().HasMaxLength(DocumentoConsts.HashLength);
            b.Property(x => x.Motivo).HasMaxLength(500);
            b.Property(x => x.Analisis).HasColumnType("text");
            // Duplicados: el mismo archivo para el mismo cliente. NO unico a proposito: con el
            // borrado logico, un documento borrado y vuelto a subir chocaria con su fantasma.
            b.HasIndex(x => new { x.OrganizacionId, x.Sha256 });
            b.HasIndex(x => new { x.OrganizacionId, x.Tipo });
            b.Property(x => x.Uuid).HasMaxLength(DocumentoConsts.UuidLength);
            b.Property(x => x.EstatusSat).HasMaxLength(DocumentoConsts.MaxEstatusSatLength);
            // Por UUID: lo que baja el Descargador 1 solo entra si el cliente no lo tenía.
            b.HasIndex(x => new { x.OrganizacionId, x.Uuid });
        });

        // AppRenglonesDeCfdi: los conceptos de cada CFDI (precio por producto, «Mi negocio»).
        builder.Entity<Proveedores.RenglonDeCfdi>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "RenglonesDeCfdi", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Uuid).HasMaxLength(DocumentoConsts.UuidLength);
            b.Property(x => x.TipoDeComprobante).HasMaxLength(2);
            b.Property(x => x.EmisorRfc).HasMaxLength(13);
            b.Property(x => x.EmisorNombre).HasMaxLength(Proveedores.RenglonDeCfdi.MaxNombre);
            b.Property(x => x.ReceptorRfc).HasMaxLength(13);
            b.Property(x => x.ReceptorNombre).HasMaxLength(Proveedores.RenglonDeCfdi.MaxNombre);
            b.Property(x => x.Moneda).HasMaxLength(5);
            b.Property(x => x.ClaveProdServ).HasMaxLength(10);
            b.Property(x => x.ClaveUnidad).HasMaxLength(5);
            b.Property(x => x.Unidad).HasMaxLength(30);
            b.Property(x => x.Descripcion).HasMaxLength(Proveedores.RenglonDeCfdi.MaxDescripcion);
            b.Property(x => x.Cantidad).HasPrecision(18, 6);
            b.Property(x => x.ValorUnitario).HasPrecision(18, 6);
            b.Property(x => x.Importe).HasPrecision(18, 2);
            b.Property(x => x.Descuento).HasPrecision(18, 2);
            b.Property(x => x.TipoDeCambio).HasPrecision(18, 6);
            b.HasIndex(x => new { x.OrganizacionId, x.ReceptorRfc, x.Fecha });
            b.HasIndex(x => new { x.OrganizacionId, x.EmisorRfc });
            b.HasIndex(x => new { x.ClaveProdServ, x.ClaveUnidad, x.Fecha });
            b.HasIndex(x => x.DocumentoId);
        });

        // AppImpuestosDelMes: el pago provisional al día de cada mes (JSON del motor sin el Excel).
        builder.Entity<Contabilidad.ImpuestosDelMes>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "ImpuestosDelMes", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Resultado).HasColumnType("text");
            b.Property(x => x.Error).HasMaxLength(Contabilidad.ImpuestosDelMes.MaxErrorLength);
            b.Property(x => x.HuellaDelPerfil).HasMaxLength(Contabilidad.ImpuestosDelMes.MaxHuellaLength);
            b.HasIndex(x => new { x.OrganizacionId, x.Anio, x.Mes }).IsUnique();
            b.HasIndex(x => new { x.PorActualizar, x.PedidoUtc });
        });

        // AppSolicitudesDeDescargaMasiva: cada solicitud al servicio de Descarga Masiva del SAT y su avance.
        builder.Entity<Contabilidad.SolicitudDeDescargaMasiva>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "SolicitudesDeDescargaMasiva", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.IdSolicitud).HasMaxLength(Contabilidad.SolicitudDeDescargaMasiva.MaxIdLength);
            b.Property(x => x.Mensaje).HasMaxLength(Contabilidad.SolicitudDeDescargaMasiva.MaxMensajeLength);
            b.Property(x => x.Paquetes).HasMaxLength(Contabilidad.SolicitudDeDescargaMasiva.MaxPaquetesLength);
            // Hora de México tal cual (así la entiende el SAT), sin zona.
            b.Property(x => x.Desde).HasColumnType("timestamp without time zone");
            b.Property(x => x.Hasta).HasColumnType("timestamp without time zone");
            b.HasIndex(x => new { x.OrganizacionId, x.Anio, x.Mes });
            b.HasIndex(x => new { x.Estado, x.RevisadaUtc });
        });

        // AppMesesSinEntrega: el cliente no entregó nada ese mes y se trabaja solo con lo que se baja del SAT.
        builder.Entity<Contabilidad.MesSinEntrega>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "MesesSinEntrega", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.HasIndex(x => new { x.OrganizacionId, x.Anio, x.Mes }).IsUnique();
        });

        // Cierre mensual — un mes de un cliente es un periodo que se concilia y se cierra.
        // AppPeriodosContables: solo los que alguna vez se cerraron (sin fila = abierto).
        builder.Entity<Contabilidad.PeriodoContable>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "PeriodosContables", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.HasIndex(x => new { x.OrganizacionId, x.Anio, x.Mes }).IsUnique();
        });

        // AppDeclaracionesDeRentas: lo que el negocio dice de sus rentas (arrendadores, locales, partes relacionadas), en JSON.
        builder.Entity<MiNegocio.DeclaracionDeRentas>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "DeclaracionesDeRentas", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Datos).IsRequired().HasColumnType("text");
            b.HasIndex(x => x.OrganizacionId).IsUnique();
        });

        // AppClasificacionesDeClientes: lo que se declara de los clientes (cuáles son gobierno y de qué nivel), JSON.
        builder.Entity<MiNegocio.ClasificacionDeClientes>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "ClasificacionesDeClientes", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Datos).IsRequired().HasColumnType("text");
            b.HasIndex(x => x.OrganizacionId).IsUnique();
        });

        // AppEntes: con quién opera el negocio, uno por RFC (su constancia, liga para facturar, notas).
        builder.Entity<global::AuxiliarContable.Entes.Ente>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "Entes", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Rfc).IsRequired().HasMaxLength(global::AuxiliarContable.Entes.Ente.MaxRfc);
            b.Property(x => x.Nombre).IsRequired().HasMaxLength(global::AuxiliarContable.Entes.Ente.MaxNombre);
            b.Property(x => x.NombreComercial).HasMaxLength(global::AuxiliarContable.Entes.Ente.MaxNombre);
            b.Property(x => x.Regimen).HasMaxLength(global::AuxiliarContable.Entes.Ente.MaxRegimen);
            b.Property(x => x.CodigoPostal).HasMaxLength(5);
            b.Property(x => x.Domicilio).HasMaxLength(global::AuxiliarContable.Entes.Ente.MaxDomicilio);
            b.Property(x => x.Actividad).HasMaxLength(global::AuxiliarContable.Entes.Ente.MaxActividad);
            b.Property(x => x.LigaDeFacturacion).HasMaxLength(global::AuxiliarContable.Entes.Ente.MaxLiga);
            b.Property(x => x.Notas).HasMaxLength(global::AuxiliarContable.Entes.Ente.MaxNotas);
            b.Property(x => x.Origen).IsRequired().HasMaxLength(20);
            b.HasIndex(x => new { x.OrganizacionId, x.Rfc }).IsUnique();
        });

        // AppCandidatos: posible personal por contratar (aún no entra a la nómina).
        builder.Entity<global::AuxiliarContable.Personal.Candidato>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "Candidatos", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Nombre).IsRequired().HasMaxLength(200);
            b.Property(x => x.Curp).HasMaxLength(18);
            b.Property(x => x.Rfc).HasMaxLength(13);
            b.Property(x => x.Puesto).HasMaxLength(100);
            b.Property(x => x.Area).HasMaxLength(100);
            b.Property(x => x.Telefono).HasMaxLength(20);
            b.Property(x => x.Domicilio).HasMaxLength(500);
            b.Property(x => x.Notas).HasMaxLength(1000);
            b.HasIndex(x => x.OrganizacionId);
        });

        // AppContratos: contratos del negocio clasificados por contraparte y clase (los REPSE siguen en su tabla).
        builder.Entity<global::AuxiliarContable.Personal.Contrato>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "Contratos", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Titulo).IsRequired().HasMaxLength(200);
            b.Property(x => x.Contraparte).IsRequired().HasMaxLength(20);
            b.Property(x => x.Clase).IsRequired().HasMaxLength(40);
            b.Property(x => x.Rfc).HasMaxLength(13);
            b.Property(x => x.NombreDeLaContraparte).HasMaxLength(254);
            b.Property(x => x.Periodicidad).HasMaxLength(20);
            b.Property(x => x.Monto).HasPrecision(18, 2);
            b.Property(x => x.Notas).HasMaxLength(2000);
            b.HasIndex(x => new { x.OrganizacionId, x.Rfc });
        });

        // AppEstablecimientos: matriz, sucursales, bodegas y oficinas del negocio.
        builder.Entity<global::AuxiliarContable.Establecimientos.Establecimiento>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "Establecimientos", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Nombre).IsRequired().HasMaxLength(150);
            b.Property(x => x.Tipo).IsRequired().HasMaxLength(20);
            b.Property(x => x.Domicilio).HasMaxLength(500);
            b.Property(x => x.CodigoPostal).HasMaxLength(5);
            b.Property(x => x.Municipio).HasMaxLength(100);
            b.Property(x => x.Estado).HasMaxLength(60);
            b.Property(x => x.Notas).HasMaxLength(1000);
            b.HasIndex(x => x.OrganizacionId);
        });

        // AppRevisionesDeBancos: lo que el cliente revisó y confirmó de cada archivo de bancos (uno por documento).
        builder.Entity<Bancos.RevisionDeBanco>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "RevisionesDeBancos", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Clase).IsRequired().HasMaxLength(30);
            b.Property(x => x.TipoDeCuenta).HasMaxLength(20);
            b.Property(x => x.Banco).HasMaxLength(80);
            b.Property(x => x.Terminacion).HasMaxLength(4);
            b.Property(x => x.PeriodoInicial).HasMaxLength(10);
            b.Property(x => x.PeriodoFinal).HasMaxLength(10);
            b.Property(x => x.Signo).HasMaxLength(20);
            b.Property(x => x.SaldoInicial).HasPrecision(18, 2);
            b.Property(x => x.SaldoFinal).HasPrecision(18, 2);
            b.Property(x => x.Intereses).HasPrecision(18, 2);
            b.Property(x => x.PagoParaNoGenerarIntereses).HasPrecision(18, 2);
            b.HasIndex(x => new { x.OrganizacionId, x.DocumentoId }).IsUnique();
        });

        // AppClasificacionesDeNomina: cada documento de nómina por trabajador (o general) con materia, periodo y fundamento.
        builder.Entity<Nomina.ClasificacionDeNomina>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "ClasificacionesDeNomina", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Materia).IsRequired().HasMaxLength(20);
            b.Property(x => x.Detalle).HasMaxLength(120);
            b.Property(x => x.Periodo).HasMaxLength(60);
            b.Property(x => x.Fundamento).HasMaxLength(400);
            b.Property(x => x.Origen).IsRequired().HasMaxLength(10);
            b.Property(x => x.Nota).HasMaxLength(500);
            b.HasIndex(x => new { x.OrganizacionId, x.DocumentoId });
        });

        // AppExpedientesDePermisos: licencias y permisos del negocio con sus fechas y quién los capturó o confirmó (JSON).
        builder.Entity<Permisos.ExpedienteDePermisos>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "ExpedientesDePermisos", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Datos).IsRequired().HasColumnType("text");
            b.HasIndex(x => x.OrganizacionId).IsUnique();
        });

        // AppRestriccionesDelPatrimonio: de una no lucrativa, qué cuentas son de patrimonio restringido y qué gastos son de programas (JSON).
        builder.Entity<MiNegocio.RestriccionesDelPatrimonio>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "RestriccionesDelPatrimonio", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Datos).IsRequired().HasColumnType("text");
            b.HasIndex(x => x.OrganizacionId).IsUnique();
        });

        // AppAcercaDeLosNegocios: «platícame de tu negocio», uno por cliente; lo lee el asistente.
        builder.Entity<MiNegocio.AcercaDelNegocio>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "AcercaDeLosNegocios", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Texto).IsRequired().HasMaxLength(MiNegocio.AcercaDelNegocio.MaxTextoLength);
            b.HasIndex(x => x.OrganizacionId).IsUnique();
        });

        // AppLoQueCuentan: lo que el cliente cuenta por tema (proveedores, clientes, acreedores, nuevos…) y su revisión.
        builder.Entity<MiNegocio.LoQueCuenta>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "LoQueCuentan", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Tema).IsRequired().HasMaxLength(MiNegocio.LoQueCuenta.MaxTemaLength);
            b.Property(x => x.Titulo).IsRequired().HasMaxLength(MiNegocio.LoQueCuenta.MaxTituloLength);
            b.Property(x => x.Rfc).HasMaxLength(MiNegocio.LoQueCuenta.MaxRfcLength);
            b.Property(x => x.Texto).IsRequired().HasMaxLength(MiNegocio.LoQueCuenta.MaxTextoLength);
            b.Property(x => x.Revision).HasMaxLength(MiNegocio.LoQueCuenta.MaxRevisionLength);
            b.Property(x => x.Clasificacion).HasMaxLength(MiNegocio.LoQueCuenta.MaxClasificacionLength);
            b.Property(x => x.Cuenta).HasMaxLength(MiNegocio.LoQueCuenta.MaxCuentaLength);
            b.Property(x => x.ErrorDeRevision).HasMaxLength(MiNegocio.LoQueCuenta.MaxErrorLength);
            b.HasIndex(x => new { x.OrganizacionId, x.Tema });
            b.HasIndex(x => x.RevisionPedida);
        });

        // AppTextosDeNotas: lo que el despacho escribe en los puntos «por completar» de las notas, por ejercicio.
        builder.Entity<MiNegocio.TextoDeNota>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "TextosDeNotas", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Clave).IsRequired().HasMaxLength(MiNegocio.TextoDeNota.MaxClaveLength);
            b.Property(x => x.Texto).IsRequired().HasMaxLength(MiNegocio.TextoDeNota.MaxTextoLength);
            b.HasIndex(x => new { x.OrganizacionId, x.Anio, x.Clave }).IsUnique();
        });

        // AppConciliacionesBancarias: la ultima de cada mes, con el resultado del motor tal cual.
        // Texto y no jsonb: se guarda y se devuelve entero, nunca se consulta por dentro.
        builder.Entity<Contabilidad.ConciliacionBancaria>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "ConciliacionesBancarias", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Rfc).IsRequired().HasMaxLength(13);
            b.Property(x => x.Huella).IsRequired().HasMaxLength(Contabilidad.ContabilidadConsts.HuellaLength);
            b.Property(x => x.Resultado).IsRequired();
            b.HasIndex(x => new { x.OrganizacionId, x.Anio, x.Mes }).IsUnique();
        });

        // AppPartidasPendientes: lo decidido de cada movimiento sin factura, por su clave, para que
        // sobreviva a una nueva conciliacion.
        builder.Entity<Contabilidad.PartidaPendiente>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "PartidasPendientes", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Clave).IsRequired().HasMaxLength(Contabilidad.ContabilidadConsts.ClaveLength);
            b.Property(x => x.Descripcion).IsRequired().HasMaxLength(Contabilidad.ContabilidadConsts.MaxDescripcionLength);
            b.Property(x => x.Nota).HasMaxLength(Contabilidad.ContabilidadConsts.MaxNotaLength);
            b.Property(x => x.Respuesta).HasMaxLength(Contabilidad.ContabilidadConsts.MaxRespuestaLength);
            b.HasIndex(x => new { x.OrganizacionId, x.Anio, x.Mes, x.Clave }).IsUnique();
        });

        // Dinero que no pasa por el banco: efectivo (y cortes de caja) y lo comprado o vendido a credito.
        builder.Entity<Contabilidad.MovimientoFueraDelBanco>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "MovimientosFueraDelBanco", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Fecha).HasColumnType("date");
            b.Property(x => x.Vence).HasColumnType("date");
            b.Property(x => x.Saldado).HasColumnType("date");
            b.Property(x => x.Importe).HasPrecision(18, 2);
            b.Property(x => x.Concepto).IsRequired().HasMaxLength(Contabilidad.DineroFueraDelBancoConsts.MaxConceptoLength);
            b.Property(x => x.Contraparte).HasMaxLength(Contabilidad.DineroFueraDelBancoConsts.MaxContraparteLength);
            b.Property(x => x.Nota).HasMaxLength(Contabilidad.DineroFueraDelBancoConsts.MaxNotaLength);
            b.HasIndex(x => new { x.OrganizacionId, x.Fecha });
        });

        // Control interno: la evidencia de cada operacion (banco por su clave, o efectivo y credito por su id).
        builder.Entity<Contabilidad.EvidenciaDeOperacion>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "EvidenciasDeOperaciones", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Clave).HasMaxLength(Contabilidad.ContabilidadConsts.ClaveLength);
            b.Property(x => x.Nota).HasMaxLength(Contabilidad.ControlInternoConsts.MaxNotaLength);
            b.HasIndex(x => new { x.OrganizacionId, x.Anio, x.Mes });
        });

        // Saldos de apertura: la balanza con la que llega el cliente (uno por cliente).
        builder.Entity<Contabilidad.SaldosDeApertura>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "SaldosDeApertura", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Saldos).IsRequired().HasColumnType("text");
            b.HasIndex(x => x.OrganizacionId).IsUnique();
        });

        // Pólizas del mes: lo último que se contabilizó (JSON del motor).
        builder.Entity<Contabilidad.PolizasDelMes>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "PolizasDeMeses", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Resultado).IsRequired().HasColumnType("text");
            b.Property(x => x.DatosDeCierre).HasColumnType("text");
            b.HasIndex(x => new { x.OrganizacionId, x.Anio, x.Mes }).IsUnique();
        });

        // Nómina: los trabajadores de cada cliente y sus periodos (incidencias y cálculo del motor).
        builder.Entity<Nomina.Trabajador>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "Trabajadores", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Nombre).IsRequired().HasMaxLength(Nomina.Trabajador.MaxNombreLength);
            b.Property(x => x.Rfc).HasMaxLength(13);
            b.Property(x => x.Curp).HasMaxLength(18);
            b.Property(x => x.Nss).HasMaxLength(11);
            b.Property(x => x.SalarioDiario).HasPrecision(18, 2);
            b.Property(x => x.SalarioDiarioIntegrado).HasPrecision(18, 2);
            b.Property(x => x.PrimaVacacionalPct).HasPrecision(6, 2);
            b.Property(x => x.CreditoInfonavitTipo).HasMaxLength(20);
            b.Property(x => x.Puesto).HasMaxLength(100);
            b.Property(x => x.Area).HasMaxLength(100);
            b.Property(x => x.TipoDeContrato).HasMaxLength(30);
            b.Property(x => x.Domicilio).HasMaxLength(500);
            b.Property(x => x.CreditoInfonavitValor).HasPrecision(18, 4);
            b.Property(x => x.CreditoInfonavitNumero).HasMaxLength(10);
            b.Property(x => x.Fonacot).HasPrecision(18, 2);
            b.Property(x => x.PrimerApellido).HasMaxLength(Nomina.Trabajador.MaxNombreLength);
            b.Property(x => x.SegundoApellido).HasMaxLength(Nomina.Trabajador.MaxNombreLength);
            b.Property(x => x.CodigoPostal).HasMaxLength(5);
            b.Property(x => x.NumeroEmpleado).HasMaxLength(10);
            b.Property(x => x.Umf).HasMaxLength(3);
            b.HasIndex(x => x.OrganizacionId);
        });
        builder.Entity<Nomina.MovimientoAfiliatorio>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "MovimientosAfiliatorios", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Tipo).IsRequired().HasMaxLength(20);
            b.Property(x => x.SalarioDiario).HasPrecision(18, 2);
            b.Property(x => x.SalarioDiarioIntegrado).HasPrecision(18, 2);
            b.Property(x => x.CausaBaja).HasMaxLength(1);
            b.HasIndex(x => new { x.OrganizacionId, x.PresentadoUtc });
        });
        builder.Entity<Nomina.ContratoEspecializado>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "ContratosEspecializados", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Rol).IsRequired().HasMaxLength(10);
            b.Property(x => x.ContraparteRfc).IsRequired().HasMaxLength(13);
            b.Property(x => x.ContraparteNombre).IsRequired().HasMaxLength(Nomina.ContratoEspecializado.MaxNombreLength);
            b.Property(x => x.Objeto).IsRequired().HasMaxLength(Nomina.ContratoEspecializado.MaxObjetoLength);
            b.Property(x => x.RegistroRepse).HasMaxLength(30);
            b.Property(x => x.Trabajadores).HasColumnType("text");
            b.HasIndex(x => x.OrganizacionId);
        });
        builder.Entity<Nomina.CumplimientoRepse>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "CumplimientosRepse", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Clave).IsRequired().HasMaxLength(20);
            b.HasIndex(x => new { x.OrganizacionId, x.Anio, x.Periodo });
        });
        builder.Entity<Concentrado.PagoDeObligacion>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "PagosDeObligaciones", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Clave).IsRequired().HasMaxLength(Concentrado.PagoDeObligacion.MaxClaveLength);
            b.Property(x => x.Nota).HasMaxLength(Concentrado.PagoDeObligacion.MaxNotaLength);
            b.Property(x => x.Importe).HasPrecision(18, 2);
            b.HasIndex(x => new { x.OrganizacionId, x.Anio, x.Mes });
        });
        builder.Entity<Nomina.PeriodoDeNomina>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "PeriodosDeNomina", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Periodicidad).IsRequired().HasMaxLength(20);
            b.Property(x => x.Incidencias).HasColumnType("text");
            b.Property(x => x.Resultado).HasColumnType("text");
            b.HasIndex(x => new { x.OrganizacionId, x.Inicio });
        });

        // AppOperacionesInterpretadas: lo que Claude interpretó de cada operación (una por operación).
        builder.Entity<Contabilidad.OperacionInterpretada>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "OperacionesInterpretadas", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Huella).HasMaxLength(Contabilidad.OperacionInterpretada.HuellaLength);
            b.Property(x => x.Resultado).HasColumnType("text");
            b.Property(x => x.Error).HasMaxLength(Contabilidad.OperacionInterpretada.MaxErrorLength);
            b.HasIndex(x => x.OperacionId).IsUnique();
            b.HasIndex(x => new { x.OrganizacionId, x.Anio, x.Mes });
            b.HasIndex(x => new { x.Pedida, x.PedidaUtc });
        });

        // AppConciliacionesIntegrales: cada vuelta del botón «Conciliar» (pasos y resultado por mes, en JSON).
        builder.Entity<Contabilidad.ConciliacionIntegral>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "ConciliacionesIntegrales", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Pasos).IsRequired().HasColumnType("text");
            b.Property(x => x.Resultado).HasColumnType("text");
            b.Property(x => x.Error).HasMaxLength(Contabilidad.ConciliacionIntegral.MaxErrorLength);
            b.HasIndex(x => new { x.OrganizacionId, x.PedidaUtc });
            b.HasIndex(x => new { x.Estado, x.PedidaUtc });
        });

        // «Mis leyes»: leyes estatales y municipales que sube el cliente, lo que el motor encontró en ellas y las preguntas.
        builder.Entity<LibrosContables.PolizaManual>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "PolizasManuales", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Tipo).IsRequired().HasMaxLength(LibrosContables.PolizaManual.MaxTipoLength);
            b.Property(x => x.Concepto).IsRequired().HasMaxLength(LibrosContables.PolizaManual.MaxConceptoLength);
            b.Property(x => x.Movimientos).IsRequired();
            b.HasIndex(x => new { x.OrganizacionId, x.Anio, x.Mes });
        });

        builder.Entity<Normativa.Dof.NotaDelDof>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "NotasDelDof", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Edicion).IsRequired().HasMaxLength(Normativa.Dof.NotaDelDof.MaxCortoLength);
            b.Property(x => x.Organismo).IsRequired().HasMaxLength(Normativa.Dof.NotaDelDof.MaxOrganismoLength);
            b.Property(x => x.Titulo).IsRequired().HasMaxLength(Normativa.Dof.NotaDelDof.MaxTituloLength);
            b.Property(x => x.Materia).IsRequired().HasMaxLength(Normativa.Dof.NotaDelDof.MaxCortoLength);
            b.Property(x => x.Accion).IsRequired().HasMaxLength(Normativa.Dof.NotaDelDof.MaxCortoLength);
            b.Property(x => x.Leyes).IsRequired().HasMaxLength(Normativa.Dof.NotaDelDof.MaxLeyesLength);
            b.Property(x => x.Motivo).IsRequired().HasMaxLength(Normativa.Dof.NotaDelDof.MaxMotivoLength);
            b.HasIndex(x => x.CodNota).IsUnique();
            b.HasIndex(x => new { x.Fecha, x.Relevancia });
        });
        builder.Entity<LeyesDelCliente.LeyDelCliente>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "LeyesDeClientes", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Sha256).IsRequired().HasMaxLength(LeyesDelCliente.LeyesDelClienteConsts.MaxHuellaLength);
            b.Property(x => x.NombreDelArchivo).IsRequired().HasMaxLength(255);
            b.Property(x => x.Estado).HasMaxLength(LeyesDelCliente.LeyesDelClienteConsts.MaxEstadoLength);
            b.Property(x => x.Municipio).HasMaxLength(LeyesDelCliente.LeyesDelClienteConsts.MaxMunicipioLength);
            b.Property(x => x.Materia).HasMaxLength(LeyesDelCliente.LeyesDelClienteConsts.MaxMateriaLength);
            b.Property(x => x.Titulo).HasMaxLength(LeyesDelCliente.LeyesDelClienteConsts.MaxTituloLength);
            b.Property(x => x.HuellaAnalizada).HasMaxLength(LeyesDelCliente.LeyesDelClienteConsts.MaxHuellaLength);
            b.Property(x => x.HuellaEnCurso).HasMaxLength(LeyesDelCliente.LeyesDelClienteConsts.MaxHuellaLength);
            b.Property(x => x.Resumen).HasMaxLength(LeyesDelCliente.LeyesDelClienteConsts.MaxResumenLength);
            b.Property(x => x.Error).HasMaxLength(LeyesDelCliente.LeyesDelClienteConsts.MaxErrorLength);
            b.Property(x => x.Resultado).HasColumnType("text");
            b.Property(x => x.Biblioteca).HasMaxLength(LeyesDelCliente.LeyesDelClienteConsts.MaxBibliotecaLength);
            // Una ley por archivo y cliente: la huella vale para las subidas y para las de la biblioteca (sin documento).
            b.HasIndex(x => new { x.OrganizacionId, x.Sha256 }).IsUnique();
            b.HasIndex(x => new { x.Lectura, x.ProximoIntentoUtc });
        });
        builder.Entity<LeyesDelCliente.HallazgoDeLey>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "HallazgosDeLeyes", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Tipo).IsRequired().HasMaxLength(20);
            b.Property(x => x.Tema).HasMaxLength(60);
            b.Property(x => x.Titulo).IsRequired().HasMaxLength(300);
            b.Property(x => x.Clave).HasMaxLength(30);
            b.Property(x => x.Valor).HasMaxLength(200);
            b.Property(x => x.ValorNumerico).HasPrecision(18, 6);
            b.Property(x => x.ValorDelSistema).HasMaxLength(200);
            b.Property(x => x.Condicion).HasMaxLength(500);
            b.Property(x => x.Periodicidad).HasMaxLength(20);
            b.Property(x => x.FechaLimite).HasMaxLength(200);
            b.Property(x => x.Articulo).IsRequired().HasMaxLength(60);
            b.Property(x => x.Etiqueta).HasMaxLength(120);
            b.Property(x => x.Cita).IsRequired().HasMaxLength(2000);
            b.Property(x => x.Explicacion).HasMaxLength(2000);
            b.HasIndex(x => new { x.OrganizacionId, x.Decision });
            b.HasIndex(x => x.LeyId);
        });
        builder.Entity<LeyesDelCliente.PreguntaSobreLeyes>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "PreguntasSobreLeyes", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Pregunta).IsRequired().HasMaxLength(LeyesDelCliente.LeyesDelClienteConsts.MaxPreguntaLength);
            b.Property(x => x.Error).HasMaxLength(LeyesDelCliente.LeyesDelClienteConsts.MaxErrorLength);
            b.Property(x => x.Respuesta).HasColumnType("text");
            b.HasIndex(x => new { x.OrganizacionId, x.CreationTime });
            b.HasIndex(x => new { x.Estado, x.PedidoUtc });
        });

        // AppAnalisisNormativos: hipótesis normativa de cada cliente (pregunta, conclusión y el JSON del motor).
        builder.Entity<Normativa.AnalisisNormativo>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "AnalisisNormativos", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Pregunta).IsRequired().HasMaxLength(Normativa.AnalisisNormativo.MaxPreguntaLength);
            b.Property(x => x.ContraparteTipoDePersona).HasMaxLength(Normativa.AnalisisNormativo.MaxCortoLength);
            b.Property(x => x.ContraparteResidencia).HasMaxLength(Normativa.AnalisisNormativo.MaxCortoLength);
            b.Property(x => x.Disparadores).HasMaxLength(Normativa.AnalisisNormativo.MaxDisparadoresLength);
            b.Property(x => x.Resultado).HasColumnType("text");
            b.Property(x => x.Conclusion).HasMaxLength(Normativa.AnalisisNormativo.MaxConclusionLength);
            b.Property(x => x.Confianza).HasMaxLength(Normativa.AnalisisNormativo.MaxCortoLength);
            b.Property(x => x.Error).HasMaxLength(Normativa.AnalisisNormativo.MaxErrorLength);
            b.HasIndex(x => new { x.OrganizacionId, x.CreationTime });
            b.HasIndex(x => new { x.Estado, x.PedidoUtc });
        });

        // AppContabilidadesDeMeses: la contabilidad al día de cada mes (por actualizar, qué se hizo la última vez).
        builder.Entity<Contabilidad.ContabilidadDelMes>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "ContabilidadesDeMeses", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Resumen).HasMaxLength(Contabilidad.ContabilidadDelMes.MaxTextoLength);
            b.Property(x => x.Error).HasMaxLength(Contabilidad.ContabilidadDelMes.MaxTextoLength);
            b.HasIndex(x => new { x.OrganizacionId, x.Anio, x.Mes }).IsUnique();
            b.HasIndex(x => new { x.PorActualizar, x.PedidoUtc });
        });

        // Operaciones: factura · transacción · control interno de cada compra, gasto o venta.
        builder.Entity<Contabilidad.Operacion>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "Operaciones", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Importe).HasPrecision(18, 2);
            b.Property(x => x.Descripcion).IsRequired().HasMaxLength(Contabilidad.OperacionConsts.MaxDescripcionLength);
            b.Property(x => x.Contraparte).HasMaxLength(Contabilidad.OperacionConsts.MaxContraparteLength);
            b.Property(x => x.Uuid).HasMaxLength(Contabilidad.OperacionConsts.UuidLength);
            b.Property(x => x.Referencia).HasMaxLength(Contabilidad.OperacionConsts.MaxReferenciaLength);
            b.Property(x => x.ClaveDeMovimiento).HasMaxLength(Contabilidad.ContabilidadConsts.ClaveLength);
            b.Property(x => x.Aceptados).HasMaxLength(Contabilidad.OperacionConsts.MaxAceptadosLength);
            b.Ignore(x => x.CodigosAceptados);
            b.Property(x => x.FacturaMotivo).HasMaxLength(Contabilidad.OperacionConsts.MaxMotivoLength);
            b.Property(x => x.TransaccionMotivo).HasMaxLength(Contabilidad.OperacionConsts.MaxMotivoLength);
            b.Property(x => x.ControlMotivo).HasMaxLength(Contabilidad.OperacionConsts.MaxMotivoLength);
            b.Property(x => x.NominaMotivo).HasMaxLength(Contabilidad.OperacionConsts.MaxMotivoLength);
            b.Ignore(x => x.Ligadas);
            b.Ignore(x => x.Respondidas);
            b.HasIndex(x => new { x.OrganizacionId, x.Fecha });
            b.HasIndex(x => new { x.OrganizacionId, x.Uuid });
            b.HasIndex(x => new { x.OrganizacionId, x.ClaveDeMovimiento });
        });

        // Solicitudes de factura: lo que el cliente pide que se le timbre; conceptos en JSON (texto).
        builder.Entity<Facturacion.SolicitudDeFactura>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "SolicitudesDeFactura", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.ReceptorRfc).IsRequired().HasMaxLength(Facturacion.FacturacionConsts.RfcLength);
            b.Property(x => x.ReceptorNombre).IsRequired().HasMaxLength(Facturacion.FacturacionConsts.MaxNombreLength);
            b.Property(x => x.ReceptorCodigoPostal).IsRequired().HasMaxLength(Facturacion.FacturacionConsts.CodigoPostalLength);
            b.Property(x => x.ReceptorRegimen).IsRequired().HasMaxLength(Facturacion.FacturacionConsts.ClaveCortaLength);
            b.Property(x => x.UsoCfdi).IsRequired().HasMaxLength(Facturacion.FacturacionConsts.ClaveCortaLength);
            b.Property(x => x.FormaDePago).IsRequired().HasMaxLength(Facturacion.FacturacionConsts.ClaveCortaLength);
            b.Property(x => x.MetodoDePago).IsRequired().HasMaxLength(Facturacion.FacturacionConsts.ClaveCortaLength);
            b.Property(x => x.Conceptos).IsRequired();
            b.Property(x => x.Subtotal).HasPrecision(18, 2);
            b.Property(x => x.Iva).HasPrecision(18, 2);
            b.Property(x => x.Total).HasPrecision(18, 2);
            b.Property(x => x.NotaDelCliente).HasMaxLength(Facturacion.FacturacionConsts.MaxNotaLength);
            b.Property(x => x.Respuesta).HasMaxLength(Facturacion.FacturacionConsts.MaxNotaLength);
            b.HasIndex(x => new { x.OrganizacionId, x.Estado });
            b.HasIndex(x => x.Estado);
        });

        // Credenciales del cliente (e.firma y CIEC): lo secreto va cifrado con su propia llave
        // (CifradorDeCredenciales); RFC, numero de certificado y vigencia en claro para avisar sin descifrar.
        builder.Entity<Credenciales.CredencialesDelCliente>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "CredencialesDeClientes", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.EfirmaRfc).HasMaxLength(Credenciales.CredencialesConsts.RfcLength);
            b.Property(x => x.CiecRfc).HasMaxLength(Credenciales.CredencialesConsts.RfcLength);
            b.Property(x => x.NumeroDeCertificado).HasMaxLength(Credenciales.CredencialesConsts.NumeroDeCertificadoLength);
            b.Property(x => x.Autorizados).IsRequired().HasMaxLength(Credenciales.CredencialesDelCliente.MaxAutorizadosLength).HasDefaultValue("");
            b.HasIndex(x => x.OrganizacionId).IsUnique();
        });

        // Los vistazos que eligió cada cliente para su «Vistazo rápido» (solo del catálogo).
        builder.Entity<Concentrado.VistazoElegido>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "VistazosElegidos", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Clave).IsRequired().HasMaxLength(Concentrado.VistazoElegido.MaxClaveLength);
            b.HasIndex(x => x.OrganizacionId);
        });

        // Los sellos digitales (CSD) de cada cliente, cifrados como la e.firma.
        builder.Entity<Credenciales.SelloDigital>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "SellosDigitales", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Nombre).IsRequired().HasMaxLength(Credenciales.SelloDigital.MaxNombreLength);
            b.Property(x => x.Rfc).HasMaxLength(Credenciales.CredencialesConsts.RfcLength);
            b.Property(x => x.NumeroDeCertificado).HasMaxLength(Credenciales.CredencialesConsts.NumeroDeCertificadoLength);
            b.HasIndex(x => x.OrganizacionId);
        });

        // El NIP de cada persona: solo su huella PBKDF2 y los intentos fallidos.
        builder.Entity<Credenciales.NipDeUsuario>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "NipsDeUsuarios", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.HasIndex(x => x.UsuarioId).IsUnique();
        });

        // Bitacora de credenciales: quien vio, descargo, cambio o borro que y cuando (nunca el dato).
        builder.Entity<Credenciales.UsoDeCredencial>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "UsosDeCredenciales", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.HasIndex(x => new { x.OrganizacionId, x.CreationTime });
        });

        // Perfil fiscal — AppPerfilesFiscales (uno por organizacion) y AppDatosDePerfiles (un
        // dato por campo del catalogo, con su origen).
        builder.Entity<PerfilFiscal>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "PerfilesFiscales", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.AvisosDeLaCsf).HasMaxLength(PerfilFiscal.MaxAvisosLength);
            // UNO por cliente: dos perfiles harian ambiguo cual es «el» del cliente.
            b.HasIndex(x => x.OrganizacionId).IsUnique();
            b.HasMany(x => x.Datos).WithOne().HasForeignKey(x => x.PerfilFiscalId).IsRequired();
            b.Navigation(x => x.Datos).AutoInclude();
        });

        builder.Entity<DatoDelPerfil>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "DatosDePerfiles", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.HasKey(x => new { x.PerfilFiscalId, x.Campo });
            b.Property(x => x.Campo).HasMaxLength(64);
            b.Property(x => x.Valor).IsRequired().HasMaxLength(CamposDelPerfil.MaxValorLength);
        });

        // Aceptaciones del aviso de privacidad — tabla AppConsentimientosDePrivacidad. Solo se
        // anaden filas (es la prueba de que cada quien acepto que texto y cuando).
        builder.Entity<Privacidad.ConsentimientoDePrivacidad>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "ConsentimientosDePrivacidad", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Version).IsRequired().HasMaxLength(Privacidad.AvisoDePrivacidadConsts.MaxVersionLength);
            // Una fila por persona y version: aceptar dos veces la misma no duplica (y la
            // carrera de dos pestanas a la vez la para la base).
            b.HasIndex(x => new { x.UserId, x.Version }).IsUnique();
        });

        // Chat — AppConversaciones (una abierta por persona y cliente) y AppMensajesDeConversaciones
        // (solo se anaden). Bloques es el turno tal cual se le repite al modelo, en JSON. Texto y no
        // jsonb a proposito: jsonb reordena las claves y el discriminador de tipo tiene que ir primero.
        builder.Entity<Conversacion>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "Conversaciones", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.HasIndex(x => new { x.UsuarioId, x.OrganizacionId, x.Cerrada });
        });

        builder.Entity<MensajeDeConversacion>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "MensajesDeConversaciones", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Texto).IsRequired().HasMaxLength(ConversacionConsts.MaxTextoLength);
            b.Property(x => x.Bloques).IsRequired();
            b.HasIndex(x => new { x.ConversacionId, x.Numero }).IsUnique();
            b.HasIndex(x => x.CreadoUtc);
        });

        // AppSolicitudes: lo que el cliente le pide al despacho (un cambio que él no puede hacer) y al revés (un documento).
        builder.Entity<Solicitud>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "Solicitudes", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Texto).IsRequired().HasMaxLength(SolicitudConsts.MaxTextoLength);
            b.Property(x => x.Respuesta).HasMaxLength(SolicitudConsts.MaxRespuestaLength);
            b.HasIndex(x => new { x.OrganizacionId, x.Estado });
            b.HasIndex(x => new { x.Sentido, x.Estado });
        });

        // Intentos fallidos de un trabajo en segundo plano — tabla AppJobFailures.
        // Complementa a AbpBackgroundJobs, que cuenta los intentos pero NO guarda el
        // motivo (verificado en refs/abp). Sin ISoftDelete: la purga borra de verdad.
        builder.Entity<JobFailure>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "JobFailures", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.JobName).IsRequired().HasMaxLength(JobConsts.MaxJobNameLength);
            b.Property(x => x.ExceptionType).IsRequired()
                .HasMaxLength(JobConsts.MaxExceptionTypeLength);
            b.Property(x => x.Message).IsRequired().HasMaxLength(JobConsts.MaxMessageLength);
            b.Property(x => x.StackTrace).HasMaxLength(JobConsts.MaxStackTraceLength);
            // El panel busca los fallos de los trabajos que esta pintando, y la purga borra
            // por fecha. Es un indice compuesto porque las dos consultas van juntas: la del
            // panel pide un JobId y se queda con el AttemptedUtc mas alto.
            b.HasIndex(x => new { x.JobId, x.AttemptedUtc });
            b.HasIndex(x => x.AttemptedUtc);
        });

        // Avisos dentro de la aplicacion — tabla AppNotifications. ABP open source no trae
        // sistema de notificaciones (es de Pro). SI es multi-tenant: un aviso de un tenant
        // no es de otro. Sin ISoftDelete: la purga borra de verdad.
        builder.Entity<Notificacion>(b =>
        {
            b.ToTable(AuxiliarContableConsts.DbTablePrefix + "Notifications", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            b.Property(x => x.Title).IsRequired().HasMaxLength(NotificationConsts.MaxTitleLength);
            b.Property(x => x.Body).IsRequired().HasMaxLength(NotificationConsts.MaxBodyLength);
            b.Property(x => x.Url).HasMaxLength(NotificationConsts.MaxUrlLength);
            b.Property(x => x.RequiredPermission)
                .HasMaxLength(NotificationConsts.MaxPermissionLength);
            // Las dos formas de llegar a un aviso: por destinatario personal o por permiso.
            // Ambas ordenan siempre por fecha descendente.
            b.HasIndex(x => new { x.UserId, x.CreationTime });
            b.HasIndex(x => new { x.RequiredPermission, x.CreationTime });
            // La purga por retencion.
            b.HasIndex(x => x.CreationTime);
        });

        // Quien ha leido que — tabla AppNotificationReads. Una fila por (aviso, persona), y
        // solo cuando se lee: "no leido" es la AUSENCIA de fila. Ver la entidad.
        builder.Entity<NotificacionLeida>(b =>
        {
            b.ToTable(
                AuxiliarContableConsts.DbTablePrefix + "NotificationReads", AuxiliarContableConsts.DbSchema);
            b.ConfigureByConvention();
            // UNICO: leer dos veces no puede dejar dos filas. Ademas es el indice por el que
            // se pregunta "esta leida?" en cada aviso de la lista.
            b.HasIndex(x => new { x.NotificacionId, x.UserId }).IsUnique();
            // Que al borrar un aviso caduco se lleve por delante sus marcas de lectura lo
            // hace la propia base: si no, quedarian filas huerfanas para siempre.
            b.HasOne<Notificacion>()
                .WithMany()
                .HasForeignKey(x => x.NotificacionId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
