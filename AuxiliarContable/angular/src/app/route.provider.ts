import { ConfigStateService, PermissionService, RoutesService, eLayoutType } from '@abp/ng.core';
import { inject, provideAppInitializer } from '@angular/core';
import { environment } from '../environments/environment';
import { MiOrganizacionService } from './mi-organizacion/mi-organizacion.service';
import { AJUSTE_DEL_CHAT } from './shared/chat';

/*
 * El menú va agrupado en dos ramas en vez de una lista plana:
 *
 *   Mi cuenta  -> lo que cada usuario gestiona de SÍ MISMO
 *   Sistema    -> lo que se mira o se administra de la INSTALACIÓN
 *
 * Con siete entradas sueltas al mismo nivel no se distinguía "mi foto de perfil" de
 * "métricas del servidor", que no se parecen en nada ni las usa la misma persona. La
 * separación es la misma que ya hacen los permisos.
 *
 * Un padre se declara con `path: undefined` —no navega a ninguna parte— y los hijos lo
 * referencian por `parentName`, igual que hacen los módulos del propio ABP.
 */
const MI_CUENTA = '::Menu:MiCuenta';
const SISTEMA = '::Menu:Sistema';

/**
 * Los MODULOS del negocio: lo que se usa a diario, no la instalación.
 *
 * ⚠️ Rama propia y no dentro de «Sistema»: Sistema es administrar la INSTALACIÓN —cola de
 * trabajos, seguridad, métricas—, y quien solo usa los módulos no tiene nada que ver ahí.
 *
 * Todos sus hijos llevan permiso, así que a quien no tenga ninguno la rama le desaparece.
 */
const MODULOS = '::Menu:Modulos';

/**
 * Los cinco grupos del menú (pedido del 31-dic-2026): arriba la cartera sola y después
 * 1 datos y accesos, 2 información y asistente, 3 reportes del mes, 4 contabilidad y cálculo
 * y 5 normatividad. Son padres sin ruta (como «Mi cuenta»): LeptonX los abre como desplegable.
 * El orden dentro de cada grupo lo dan ORDEN_DEL_CLIENTE y ORDEN_DEL_EQUIPO.
 */
const GRUPO_DATOS = '::Menu:GrupoDatos';
const GRUPO_INFORMACION = '::Menu:GrupoInformacion';
const GRUPO_REPORTES = '::Menu:GrupoReportes';
const GRUPO_CONTABILIDAD = '::Menu:GrupoContabilidad';
const GRUPO_NORMATIVIDAD = '::Menu:GrupoNormatividad';
const GRUPOS = [GRUPO_DATOS, GRUPO_INFORMACION, GRUPO_REPORTES, GRUPO_CONTABILIDAD, GRUPO_NORMATIVIDAD];

/** A qué grupo va cada entrada. */
export const GRUPO_DE: Record<string, string> = {
  '::Menu:PerfilFiscal': GRUPO_DATOS,
  '::Menu:MiNegocio': GRUPO_DATOS,
  '::Menu:Credenciales': GRUPO_DATOS,
  '::Menu:MiInformacion': GRUPO_INFORMACION,
  '::Menu:Asistente': GRUPO_INFORMACION,
  '::Menu:ConciliacionMensual': GRUPO_INFORMACION,
  '::Menu:Impuestos': GRUPO_REPORTES,
  '::Menu:EstadosFinancieros': GRUPO_REPORTES,
  '::Menu:Carpeta': GRUPO_REPORTES,
  '::Menu:Concentrado': GRUPO_REPORTES,
  '::Menu:Mesa': GRUPO_CONTABILIDAD,
  '::Menu:SistemaConciliado': GRUPO_CONTABILIDAD,
  '::Menu:LibrosContables': GRUPO_CONTABILIDAD,
  '::Menu:Conciliacion': GRUPO_CONTABILIDAD,
  '::Menu:Nomina': GRUPO_CONTABILIDAD,
  '::Menu:Leyes': GRUPO_NORMATIVIDAD,
  '::Menu:DofDelDia': GRUPO_NORMATIVIDAD,
  '::Menu:MisLeyes': GRUPO_NORMATIVIDAD,
  '::Menu:LeyesPorActualizar': GRUPO_NORMATIVIDAD,
  '::Menu:Sentencias': GRUPO_NORMATIVIDAD,
  '::Menu:CoberturaMunicipal': GRUPO_NORMATIVIDAD,
};

/**
 * Cómo ve el menú el cliente, en este orden (lo demás que le toque va después). «Inicio» sigue arriba.
 * El del auxiliar y el despacho se define aparte.
 */
export const ORDEN_DEL_CLIENTE = [
  '::Menu:PerfilFiscal',
  '::Menu:MiNegocio',
  '::Menu:Credenciales',
  '::Menu:MiInformacion',
  '::Menu:Asistente',
  '::Menu:Impuestos',
  '::Menu:EstadosFinancieros',
  '::Menu:Carpeta',
  '::Menu:Concentrado',
  '::Menu:Nomina',
  '::Menu:Conciliacion',
  '::Menu:Leyes',
  '::Menu:DofDelDia',
  '::Menu:MisLeyes',
  '::Menu:Sentencias',
  '::Menu:Ayuda',
];

/**
 * El orden del menú del despacho y del auxiliar (pedido del 2-dic-2026). «Inicio» va primero
 * por su propio `order`. «Cartera» solo la ve el despacho (Owner): al auxiliar se le oculta.
 */
export const ORDEN_DEL_EQUIPO = [
  '::Menu:Cartera',
  '::Menu:PerfilFiscal',
  '::Menu:MiNegocio',
  '::Menu:Credenciales',
  '::Menu:MiInformacion',
  '::Menu:Asistente',
  '::Menu:ConciliacionMensual',
  '::Menu:Impuestos',
  '::Menu:EstadosFinancieros',
  '::Menu:Carpeta',
  '::Menu:Concentrado',
  '::Menu:Mesa',
  '::Menu:SistemaConciliado',
  '::Menu:LibrosContables',
  '::Menu:Conciliacion',
  '::Menu:Nomina',
  '::Menu:Leyes',
  '::Menu:DofDelDia',
  '::Menu:MisLeyes',
  '::Menu:LeyesPorActualizar',
  '::Menu:Sentencias',
  '::Menu:CoberturaMunicipal',
  '::Menu:Ayuda',
];

/** Quién es «el despacho» (Owner o Developer): los únicos con permiso de roles. El auxiliar es Administrador. */
export const POLITICA_DEL_DESPACHO = 'AuxiliarContable.Organizaciones && AbpIdentity.Roles';

export const APP_ROUTE_PROVIDER = [
  provideAppInitializer(() => {
    configureRoutes();
  }),
];

function configureRoutes() {
  const routes = inject(RoutesService);
  const config = inject(ConfigStateService);
  const miOrganizacion = inject(MiOrganizacionService);
  const permisos = inject(PermissionService);

  // Ni "Vincular Telegram" ni "Foto de perfil" llevan requiredPolicy —cada usuario
  // gestiona LO SUYO, sin permiso de por medio— pero sin policy ABP las muestra siempre,
  // también a quien no ha iniciado sesión. Se registran invisibles y se encienden al
  // haber sesión.
  //
  // El PADRE también: si no, un anónimo vería "Mi cuenta" abriendo un submenú vacío.
  //
  // Esto es solo presentación: las rutas ya están protegidas por authGuard, así que un
  // anónimo que las escriba a mano acaba en el login igualmente.
  config.getOne$('currentUser').subscribe(usuario => {
    const anonimo = !usuario?.isAuthenticated;
    routes.patch(MI_CUENTA, { invisible: anonimo });

    // Los iconos de las rutas que registra ABP, al estilo de trazo del design system. Va
    // aquí y no arriba porque sus módulos las añaden en su propio arranque, que puede
    // correr después de este.
    routes.patch('AbpUiNavigation::Menu:Administration', { iconClass: 'bi bi-sliders', order: 80 });
    routes.patch('AbpIdentity::Menu:IdentityManagement', { iconClass: 'bi bi-people' });
    routes.patch('AbpIdentity::Users', { iconClass: 'bi bi-people', order: 1 });
    routes.patch('AbpIdentity::Roles', { iconClass: 'bi bi-shield-lock', order: 2 });
    routes.patch('::Menu:Ayuda', { invisible: anonimo });
    routes.patch('::Menu:MiNegocio', { invisible: anonimo });
    routes.patch('::Menu:EstadosFinancieros', { invisible: anonimo });
    routes.patch('::Menu:Carpeta', { invisible: anonimo });
    routes.patch('::Menu:Nomina', { invisible: anonimo });
    routes.patch('::Menu:Impuestos', { invisible: anonimo });
    routes.patch('::Menu:Leyes', { invisible: anonimo });
    routes.patch('::Menu:MisLeyes', { invisible: anonimo });
    routes.patch('::Menu:DofDelDia', { invisible: anonimo });
    routes.patch('::Menu:Sentencias', { invisible: anonimo });
    routes.patch('::Menu:Credenciales', { invisible: anonimo });
    // El chat solo si está encendido en el servidor (sin API de Claude se trabaja por pantallas).
    const chat = String(config.getSetting(AJUSTE_DEL_CHAT)).toLowerCase() === 'true';
    routes.patch('::Menu:Asistente', { invisible: anonimo || !chat });
    // Oculta: sus pestañas (correo SMTP y zona horaria) no aplican aquí y sus permisos
    // están apagados (AuxiliarContablePermissionDefinitionProvider.PostDefine); la pantalla
    // quedaría vacía. El correo se configura en el servidor (Brevo).
    routes.patch('AbpSettingManagement::Settings', { invisible: true });
    // ⚠️ Cada entrada sin `requiredPolicy` necesita SU patch. Se registran invisibles y esta
    // lista es lo único que las enciende: a la portada se le olvidó al añadirla y
    // simplemente no salía en el menú — sin error, sin traza, y con la clave de traducción
    // resolviendo perfectamente. Se vio listando el menú del navegador.
    routes.patch('::Cuenta:Resumen', { invisible: anonimo });
    routes.patch('::Menu:Telegram', { invisible: anonimo });
    routes.patch('::Menu:ProfilePicture', { invisible: anonimo });
    routes.patch('::Menu:Sessions', { invisible: anonimo });
    routes.patch('::Menu:SeguridadCuenta', { invisible: anonimo });
    routes.patch('::Menu:Notifications', { invisible: anonimo });

    // «Mi organización», solo a quien pertenece a alguna (los clientes). No hay permiso que
    // lo diga: se pregunta. Para el equipo la lista viene vacía y la entrada no sale.
    // El orden del menú del cliente (pedido del 2-dic-2026); el del equipo del despacho se queda como está.
    if (!anonimo && !permisos.getGrantedPolicy('AuxiliarContable.Organizaciones')) {
      ORDEN_DEL_CLIENTE.forEach((nombre, i) => routes.patch(nombre, { order: 1 + (i + 1) / 100 }));
    } else if (!anonimo) {
      ORDEN_DEL_EQUIPO.forEach((nombre, i) => routes.patch(nombre, { order: 1 + (i + 1) / 100 }));
    }

    // Los grupos, con sesión; la cartera sola hasta arriba y la ayuda después de los grupos.
    GRUPOS.forEach(g => routes.patch(g, { invisible: anonimo }));
    routes.patch('::Menu:Cartera', { order: 0.5 });
    routes.patch('::Menu:Ayuda', { order: 3 });

    routes.patch('::Menu:MiOrganizacion', { invisible: true });
    if (!anonimo) {
      miOrganizacion.getList().subscribe({
        next: lista => routes.patch('::Menu:MiOrganizacion', { invisible: !lista.length }),
        error: () => undefined,
      });
    }
  });

  routes.add([
    // La portada: con el chat encendido lleva al chat; apagado, cifras del mes y atajos (InicioComponent).
    {
      path: '/',
      name: '::Menu:Inicio',
      iconClass: 'bi bi-house',
      order: 1,
      layout: eLayoutType.application,
    },

    // La hoja concentrado: cuánto debe el cliente y de dónde sale cada cifra. Cliente y despacho.
    {
      path: '/concentrado',
      name: '::Menu:Concentrado',
      parentName: GRUPO_DE['::Menu:Concentrado'],
      iconClass: 'bi bi-clipboard-data',
      order: 1.05,
      layout: eLayoutType.application,
    },

    // Mi negocio: «platícame de tu negocio»; lo lee el asistente. Cliente y despacho (patch de arriba).
    {
      path: '/mi-negocio',
      name: '::Menu:MiNegocio',
      parentName: GRUPO_DE['::Menu:MiNegocio'],
      iconClass: 'bi bi-shop',
      order: 1.055,
      layout: eLayoutType.application,
      invisible: true,
    },

    // Impuestos por pagar. Cliente y despacho (patch de arriba).
    {
      path: '/impuestos',
      name: '::Menu:Impuestos',
      parentName: GRUPO_DE['::Menu:Impuestos'],
      iconClass: 'bi bi-cash-coin',
      order: 1.04,
      layout: eLayoutType.application,
      invisible: true,
    },

    // Carpeta del mes: el registrador para imprimir. Cliente y despacho (patch de arriba).
    {
      path: '/carpeta',
      name: '::Menu:Carpeta',
      parentName: GRUPO_DE['::Menu:Carpeta'],
      iconClass: 'bi bi-folder2-open',
      order: 1.065,
      layout: eLayoutType.application,
      invisible: true,
    },

    // Estados financieros: balance general en ramas, resultados, flujos, notas y proveedores. Cliente y despacho.
    {
      path: '/estados-financieros',
      name: '::Menu:EstadosFinancieros',
      parentName: GRUPO_DE['::Menu:EstadosFinancieros'],
      iconClass: 'bi bi-diagram-3',
      order: 1.06,
      layout: eLayoutType.application,
      invisible: true,
    },

    // El chat con IA. Invisible hasta saber si está encendido (patch de arriba).
    {
      path: '/asistente',
      name: '::Menu:Asistente',
      parentName: GRUPO_DE['::Menu:Asistente'],
      iconClass: 'bi bi-stars',
      order: 1.1,
      layout: eLayoutType.application,
      invisible: true,
    },

    // «Subir ley municipal»: Mis leyes del cliente (lo que el asistente no conoce). Para todos con sesión (patch de arriba).
    {
      path: '/mis-leyes',
      name: '::Menu:MisLeyes',
      parentName: GRUPO_DE['::Menu:MisLeyes'],
      iconClass: 'bi bi-upload',
      order: 1.84,
      layout: eLayoutType.application,
      invisible: true,
    },
    {
      path: '/dof',
      name: '::Menu:DofDelDia',
      parentName: GRUPO_DE['::Menu:DofDelDia'],
      iconClass: 'bi bi-newspaper',
      order: 1.845,
      layout: eLayoutType.application,
      invisible: true,
    },
    // Las leyes que subieron los clientes y cuáles actualizar a mano: solo el equipo.
    {
      path: '/leyes-por-actualizar',
      name: '::Menu:LeyesPorActualizar',
      parentName: GRUPO_DE['::Menu:LeyesPorActualizar'],
      iconClass: 'bi bi-journal-arrow-up',
      order: 1.48,
      layout: eLayoutType.application,
      requiredPolicy: 'AuxiliarContable.Organizaciones',
    },
    // Leyes, reglamentos, RMF y NIF del motor fiscal, sin IA. Para todos con sesión (patch de arriba).
    {
      path: '/leyes',
      name: '::Menu:Leyes',
      parentName: GRUPO_DE['::Menu:Leyes'],
      iconClass: 'bi bi-journal-text',
      order: 1.85,
      layout: eLayoutType.application,
      invisible: true,
    },

    // e.firma y CIEC de cada cliente, cifradas; ver contraseñas pide NIP. Para todos con sesión (patch de arriba).
    {
      path: '/credenciales',
      name: '::Menu:Credenciales',
      parentName: GRUPO_DE['::Menu:Credenciales'],
      iconClass: 'bi bi-shield-lock',
      order: 1.7,
      layout: eLayoutType.application,
      invisible: true,
    },

    // Tesis y jurisprudencias fiscales del TFJA y la SCJN, con su conclusión. Para todos con sesión (patch de arriba).
    {
      path: '/sentencias',
      name: '::Menu:Sentencias',
      parentName: GRUPO_DE['::Menu:Sentencias'],
      iconClass: 'bi bi-bank',
      order: 1.86,
      layout: eLayoutType.application,
      invisible: true,
    },

    // La cartera: solo el despacho (Owner); ni el auxiliar ni los clientes (pedido del 2-dic-2026).
    {
      path: '/cartera',
      name: '::Menu:Cartera',
      iconClass: 'bi bi-grid-3x3-gap',
      order: 1.4,
      layout: eLayoutType.application,
      requiredPolicy: POLITICA_DEL_DESPACHO,
    },

    // Qué municipios cubre la biblioteca de reglamentos y qué clientes quedan fuera: solo el equipo.
    {
      path: '/cobertura-municipal',
      name: '::Menu:CoberturaMunicipal',
      parentName: GRUPO_DE['::Menu:CoberturaMunicipal'],
      iconClass: 'bi bi-map',
      order: 1.45,
      layout: eLayoutType.application,
      requiredPolicy: 'AuxiliarContable.Organizaciones',
    },

    // La mesa de trabajo del despacho: solo el equipo (lleva permiso, ABP la oculta a los clientes).
    {
      path: '/mesa',
      name: '::Menu:Mesa',
      parentName: GRUPO_DE['::Menu:Mesa'],
      iconClass: 'bi bi-stars',
      order: 1.45,
      layout: eLayoutType.application,
      requiredPolicy: 'AuxiliarContable.Organizaciones',
    },

    // Sistema: la bitácora de lo conciliado con muchos filtros (luz fiscal y contable). Solo el equipo.
    {
      path: '/sistema',
      name: '::Menu:SistemaConciliado',
      parentName: GRUPO_DE['::Menu:SistemaConciliado'],
      iconClass: 'bi bi-funnel',
      order: 1.455,
      layout: eLayoutType.application,
      requiredPolicy: 'AuxiliarContable.Organizaciones',
    },
    {
      path: '/contabilidad',
      name: '::Menu:LibrosContables',
      parentName: GRUPO_DE['::Menu:LibrosContables'],
      iconClass: 'bi bi-journal-bookmark',
      order: 1.457,
      layout: eLayoutType.application,
      requiredPolicy: 'AuxiliarContable.Organizaciones',
    },

    // Nómina: el despacho la captura y calcula; el cliente la consulta (pedido del 2-dic-2026).
    {
      path: '/nomina',
      name: '::Menu:Nomina',
      parentName: GRUPO_DE['::Menu:Nomina'],
      iconClass: 'bi bi-person-badge',
      order: 1.46,
      layout: eLayoutType.application,
      invisible: true,
    },


    // Mi información: facturas, dinero, control interno y todo (cada operación con sus tres patas). Mismo criterio.
    {
      path: '/mi-informacion',
      name: '::Menu:MiInformacion',
      parentName: GRUPO_DE['::Menu:MiInformacion'],
      iconClass: 'bi bi-folder2-open',
      order: 1.7,
      layout: eLayoutType.application,
    },

    // El cierre del mes: conciliación bancaria (motor fiscal), partidas sin factura y cierre. El
    // cliente también entra (ve su mes y contesta lo que le preguntan); el servidor decide qué ve.
    // Conciliación mensual: el auxiliar carga el mes completo del cliente y concilia (solo el equipo).
    {
      path: '/conciliacion-mensual',
      name: '::Menu:ConciliacionMensual',
      parentName: GRUPO_DE['::Menu:ConciliacionMensual'],
      iconClass: 'bi bi-calendar2-check',
      order: 1.75,
      layout: eLayoutType.application,
      requiredPolicy: 'AuxiliarContable.Organizaciones',
    },
    {
      path: '/conciliacion',
      name: '::Menu:Conciliacion',
      parentName: GRUPO_DE['::Menu:Conciliacion'],
      iconClass: 'bi bi-arrow-left-right',
      order: 1.8,
      layout: eLayoutType.application,
    },

    // El perfil fiscal: para el cliente, el suyo; para el despacho, el de cada cliente. Sin
    // permiso propio: quién ve y cambia qué lo decide el servidor (Autorizador, 404 a lo ajeno).
    {
      path: '/perfil-fiscal',
      name: '::Menu:PerfilFiscal',
      parentName: GRUPO_DE['::Menu:PerfilFiscal'],
      iconClass: 'bi bi-person-lines-fill',
      order: 2,
      layout: eLayoutType.application,
    },

    // --- Los cinco grupos (31-dic-2026). Invisibles hasta haber sesión (patch de arriba). ---
    ...GRUPOS.map((name, i) => ({
      path: undefined,
      name,
      iconClass: ['bi bi-person-badge', 'bi bi-chat-square-text', 'bi bi-bar-chart-line', 'bi bi-journal-bookmark', 'bi bi-bank'][i],
      order: 2 + (i + 1) / 10,
      layout: eLayoutType.application,
      invisible: true,
    })),

    // --- Mi cuenta -------------------------------------------------------------
    //
    // ⚠️⚠️ El padre se queda SIN ruta, y las dos razones importan.
    //
    // 1. LeptonX trata un padre con hijos como un desplegable y **se salta su `path`**:
    //    comprobado en el navegador — pulsar «Mi cuenta» abre el submenú y la URL no cambia.
    // 2. Peor: declarando la MISMA ruta en el padre y en el hijo, el hijo **no llega a
    //    pintarse**. También comprobado — «Resumen» no salía en el menú y no fallaba nada.
    //
    // Así que el grupo agrupa y la portada entra como su primera entrada, que es además lo
    // que hacen GitHub o Google. Antes esto era un grupo de cinco hermanas y cada una abría
    // una tarjeta suelta en una pantalla en blanco.
    {
      path: undefined,
      name: MI_CUENTA,
      iconClass: 'bi bi-person-circle',
      order: 20,
      layout: eLayoutType.application,
      // Arranca oculto; la suscripción de arriba lo muestra al haber sesión.
      invisible: true,
    },
    {
      // La portada de la cuenta. Ver el comentario del padre para por qué la ruta vive aquí
      // y no allí.
      path: '/mi-cuenta',
      name: '::Cuenta:Resumen',
      parentName: MI_CUENTA,
      iconClass: 'bi bi-person-badge',
      order: 0,
      layout: eLayoutType.application,
      invisible: true,
    },
    {
      path: '/seguridad',
      name: '::Menu:SeguridadCuenta',
      parentName: MI_CUENTA,
      iconClass: 'bi bi-shield-lock',
      order: 0.5,
      layout: eLayoutType.application,
      invisible: true,
    },
    {
      path: '/sessions',
      name: '::Menu:Sessions',
      parentName: MI_CUENTA,
      iconClass: 'bi bi-laptop',
      order: 1,
      layout: eLayoutType.application,
      invisible: true,
    },
    {
      path: '/profile-picture',
      name: '::Menu:ProfilePicture',
      parentName: MI_CUENTA,
      iconClass: 'bi bi-image',
      order: 3,
      layout: eLayoutType.application,
      invisible: true,
    },
    {
      path: '/telegram',
      name: '::Menu:Telegram',
      parentName: MI_CUENTA,
      iconClass: 'bi bi-telegram',
      order: 2,
      layout: eLayoutType.application,
      invisible: true,
    },
    {
      // La campana de la barra superior lleva aquí, pero la entrada de menú también hace
      // falta: en móvil la barra se pliega y la campana deja de estar a la vista.
      path: '/notifications',
      name: '::Menu:Notifications',
      parentName: MI_CUENTA,
      iconClass: 'bi bi-bell',
      order: 4,
      layout: eLayoutType.application,
      invisible: true,
    },
    {
      path: '/api-keys',
      name: '::Menu:ApiKeys',
      parentName: MI_CUENTA,
      iconClass: 'bi bi-key',
      order: 5,
      layout: eLayoutType.application,
      // Lleva permiso propio, así que ABP ya la oculta a quien no lo tiene: no necesita
      // el apaño de 'invisible' de sus hermanas.
      requiredPolicy: 'AuxiliarContable.ApiKeys',
    },

    // Junto a Usuarios y Roles: invitar es la forma normal de dar de alta a alguien.
    {
      path: '/invitaciones',
      name: '::Menu:Invitaciones',
      parentName: 'AbpIdentity::Menu:IdentityManagement',
      iconClass: 'bi bi-envelope-plus',
      order: 3,
      layout: eLayoutType.application,
      requiredPolicy: 'AbpIdentity.Users.Create',
    },

    // Los clientes del despacho y sus personas. Decide quién ve qué.
    {
      path: '/organizaciones',
      name: '::Menu:Organizaciones',
      parentName: 'AbpIdentity::Menu:IdentityManagement',
      iconClass: 'bi bi-building',
      order: 4,
      layout: eLayoutType.application,
      requiredPolicy: 'AuxiliarContable.Organizaciones',
    },

    // La organización de cada cliente: su gente y su papel. Se enciende arriba si pertenece a alguna.
    {
      path: '/mi-organizacion',
      name: '::Menu:MiOrganizacion',
      parentName: MI_CUENTA,
      iconClass: 'bi bi-building',
      order: 0,
      layout: eLayoutType.application,
      invisible: true,
    },

    // Quién hizo qué: para el equipo (el Developer no aparece nunca).
    {
      path: '/actividad',
      name: '::Menu:Actividad',
      parentName: 'AbpIdentity::Menu:IdentityManagement',
      iconClass: 'bi bi-clock-history',
      order: 5,
      layout: eLayoutType.application,
      requiredPolicy: 'AuxiliarContable.Actividad',
    },

    // El manual: cada uno ve el de su rol. Sin permiso, pero solo con sesión.
    {
      path: '/ayuda',
      name: '::Menu:Ayuda',
      iconClass: 'bi bi-question-circle',
      order: 95,
      layout: eLayoutType.application,
    },

    // --- Modulos del cliente ---------------------------------------------------
    {
      path: undefined,
      name: MODULOS,
      iconClass: 'bi bi-grid',
      order: 50,
      layout: eLayoutType.application,
      // Sin 'invisible': sus hijos llevan permiso, asi que quien no tenga ninguno no ve
      // la rama.
    },

    // --- Sistema ---------------------------------------------------------------
    {
      path: undefined,
      name: SISTEMA,
      iconClass: 'bi bi-hdd-stack',
      order: 90,
      layout: eLayoutType.application,
      // Sin 'invisible': todos sus hijos llevan permiso, así que a quien no tenga ninguno
      // no le queda nada que ver debajo.
    },
    {
      path: '/system-status',
      name: '::Menu:SystemStatus',
      parentName: SISTEMA,
      iconClass: 'bi bi-activity',
      order: 0,
      layout: eLayoutType.application,
      requiredPolicy: 'AuxiliarContable.SystemStatus',
    },
    {
      path: '/metrics',
      name: '::Menu:Metrics',
      parentName: SISTEMA,
      iconClass: 'bi bi-graph-up',
      order: 1,
      layout: eLayoutType.application,
      requiredPolicy: 'AuxiliarContable.Metrics',
    },
    {
      path: '/audit',
      name: '::Menu:Audit',
      parentName: SISTEMA,
      iconClass: 'bi bi-journal-text',
      order: 15,
      layout: eLayoutType.application,
      requiredPolicy: 'AuxiliarContable.AuditLogs',
    },
    {
      path: '/alertas',
      name: '::Menu:Alertas',
      parentName: SISTEMA,
      iconClass: 'bi bi-bell',
      order: 16,
      layout: eLayoutType.application,
      requiredPolicy: 'AuxiliarContable.Metrics.ManageSettings',
    },
    {
      path: '/security',
      name: '::Menu:Security',
      parentName: SISTEMA,
      iconClass: 'bi bi-shield-check',
      order: 2,
      layout: eLayoutType.application,
      requiredPolicy: 'AuxiliarContable.Security.BlockedIps',
    },
    {
      path: '/branding',
      name: '::Menu:Branding',
      parentName: SISTEMA,
      iconClass: 'bi bi-palette',
      order: 4,
      layout: eLayoutType.application,
      requiredPolicy: 'AuxiliarContable.Branding',
    },
    {
      path: '/jobs',
      name: '::Menu:Jobs',
      parentName: SISTEMA,
      iconClass: 'bi bi-list-task',
      order: 5,
      layout: eLayoutType.application,
      requiredPolicy: 'AuxiliarContable.Jobs',
    },
    // Explorador de BD: solo en Development.
    ...(environment.production
      ? []
      : [
          {
            path: '/db-explorer',
            name: '::Menu:DbExplorer',
            parentName: SISTEMA,
            iconClass: 'bi bi-table',
            order: 6,
            layout: eLayoutType.application,
            requiredPolicy: 'AuxiliarContable.DbExplorer',
          },
          {
            path: '/design-system',
            name: 'Design system',
            parentName: SISTEMA,
            iconClass: 'bi bi-palette2',
            order: 7,
            layout: eLayoutType.application,
            requiredPolicy: 'AuxiliarContable.DbExplorer',
          },
        ]),
  ]);
}
