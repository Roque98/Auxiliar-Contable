/**
 * El manual de la consola. Es contenido, no lógica: está aquí y no en la base para que viaje
 * con el código que describe (si cambia una pantalla, cambia en el mismo commit).
 *
 * ⚠️ Cada tema dice QUÉ PERMISO hace falta para lo que explica, y solo se enseña a quien lo
 * tiene. No va por rol: el Owner puede cambiar los permisos de cada rol, y un manual por rol
 * explicaría pantallas que esa persona ya no ve (o callaría las que sí).
 */

export interface Tema {
  titulo: string;
  icono: string;
  /** Párrafos cortos. */
  texto?: string[];
  /** Pasos numerados. */
  pasos?: string[];
  /** Un consejo o una advertencia al final. */
  nota?: string;
  /** Pantalla a la que lleva, si la hay. */
  ruta?: string;
  /** Basta con UNO de estos permisos. Sin permisos: para todo el mundo. */
  permisos?: string[];
  /**
   * Se esconde a quien tenga ALGUNO de estos. Para lo que solo aplica al cliente: al equipo
   * (que ve a todos los clientes) le explicaría algo que no le pasa.
   */
  salvoPermisos?: string[];
  /** Nivel mínimo en la jerarquía (3 = Developer). Solo para lo que no depende de un permiso. */
  nivelMinimo?: number;
  /** Solo si el chat con IA está encendido en el servidor (sin API de Claude se esconde). */
  chat?: boolean;
}

export interface Seccion {
  titulo: string;
  temas: Tema[];
}

export const RESUMEN_POR_NIVEL: Record<number, { rol: string; texto: string }> = {
  0: { rol: 'Usuario', texto: 'Ves y subes la información de tu organización (según tu papel en ella) y gestionas tu propia cuenta.' },
  1: { rol: 'Administrador', texto: 'Ves la información de todos los clientes, los organizas y das de alta a los Usuarios.' },
  2: { rol: 'Owner', texto: 'Eres el dueño del negocio: gestionas a tu gente, sus roles y la imagen de la consola.' },
  3: { rol: 'Developer', texto: 'Mantienes la consola: tienes todos los permisos y nadie más ve tu cuenta.' },
};

export const SECCIONES: Seccion[] = [
  {
    titulo: 'Lo básico',
    temas: [
      {
        titulo: 'Entrar por primera vez',
        icono: 'bi-box-arrow-in-right',
        pasos: [
          'Abre el enlace del correo «Tu invitación a Auxiliar contable». Vale 7 días y sirve una sola vez.',
          'Elige tu usuario y tu contraseña. Al hacerlo tu correo queda confirmado.',
          'Entra con tu usuario (o tu correo) y la contraseña que elegiste.',
        ],
        nota: '¿Te dieron la cuenta sin invitación? Entra con el usuario y la contraseña que te pasaron y cámbiala en «Seguridad».',
      },
      {
        titulo: 'Protege tu cuenta',
        icono: 'bi-shield-lock',
        ruta: '/seguridad',
        pasos: [
          'Ve a Mi cuenta → Seguridad.',
          'Registra tu correo y escribe el código que te llega para verificarlo.',
          'Registra tu celular con código de país (por ejemplo +52 55 1234 5678).',
          'Activa la verificación en dos pasos: al entrar, además de la contraseña, te pediremos un código.',
          'Guarda los 10 códigos de recuperación que aparecen al activarla: cada uno te deja entrar una vez si no te llega el código.',
        ],
        nota: 'Nadie del despacho te va a pedir un código por teléfono ni mensaje. Si alguien lo hace, no se lo des.',
      },
      {
        titulo: 'Si olvidas la contraseña',
        icono: 'bi-key',
        pasos: [
          'En la pantalla de entrar, pulsa «¿Olvidaste tu contraseña?» y escribe tu correo.',
          'Te llega un correo con un botón para elegir una nueva. El enlace caduca pronto y sirve una vez.',
        ],
        nota: 'Si no tienes correo verificado, pide a quien te dio de alta que te ponga una contraseña nueva.',
      },
      {
        titulo: 'Tu cuenta',
        icono: 'bi-person-circle',
        ruta: '/mi-cuenta',
        texto: [
          'Desde el menú de tu nombre llegas a Mi cuenta: tus datos, tu seguridad, tu foto, tus sesiones y tus avisos.',
          'En Sesiones ves desde qué equipos has entrado y puedes cerrar las que no reconozcas.',
        ],
      },
      {
        titulo: 'Trucos',
        icono: 'bi-lightbulb',
        texto: [
          'Ctrl + K (⌘ + K en Mac) abre el buscador para saltar a cualquier pantalla.',
          'El botón del sol / la luna, arriba a la derecha, cambia entre modo claro y oscuro.',
        ],
      },
    ],
  },
  {
    titulo: 'Asistente',
    temas: [
      {
        titulo: 'Platica con el asistente',
        icono: 'bi-chat-dots',
        ruta: '/asistente',
        chat: true,
        salvoPermisos: ['AuxiliarContable.Organizaciones'],
        pasos: [
          'Ábrelo en «Asistente» (o desde «Inicio»): escríbele como a tu contador, con tus palabras y de lo que quieras: «tengo una panadería», «¿qué me falta?», «¿me conviene…?».',
          'Antes de hacer algo, pregúntale: «voy a comprar una camioneta», «me quieren pagar en efectivo», «me salió un cliente en Estados Unidos». Revisa la ley con tu perfil y te dice qué cuidar: si lo puedes deducir, a nombre de quién va la factura, cómo pagar y qué guardar.',
          'Con el clip (o arrastrando) le mandas hasta 100 archivos por mensaje: facturas XML (o todas juntas en un .zip, como las baja el portal del SAT: entran solo las tuyas y que no estaban), estados de cuenta, comprobantes de transferencia, control interno (notas, reportes, también en Excel), nómina (lista de raya, SUA, cédulas del IMSS, también en Excel), tickets o tu constancia. Adivina qué es cada uno por su nombre (lo cambias con un toque si se equivoca), los guarda en tus documentos y te dice qué llegó. Si mandas una factura y antes ya habías mandado su transferencia (o al revés), busca la pareja: si solo hay una del mismo importe en fechas cercanas la amarra sola; si hay varias, te pregunta cuál es y la amarra cuando le contestas. También te recuerda lo que sigue sin factura o sin pago. No tienes que esperar: lo demás se hace solo. Un PDF se reconoce por lo que dice (sin IA): si es una ley o un reglamento pasa solo a «Mis leyes» con su estado y municipio (si no se ve claro de dónde es, te lo pregunta), y si es un estado de cuenta queda en su apartado aunque lo hayas mandado con otro tipo.',
          'Al despacho le baja las facturas del SAT con la e.firma guardada del cliente («descarga las facturas de noviembre», «¿ya bajaron?») y trae solas las de meses anteriores que pagan sus complementos de pago (eso también lo revisa el sistema cada día); la contraseña de la e.firma nunca va en el chat, se sube en Credenciales. Pídele tus datos en Excel, PDF, Word, PowerPoint o CSV («pásame mis gastos de octubre en Excel», «hazme una presentación con mis impuestos del año»): lo arma y abajo de su respuesta sale el botón para bajarlo. Cualquier respuesta con tabla trae además sus botones de Excel y PDF. Si la respuesta es un cálculo o una proyección (finiquito, retención, aguinaldo, nómina, impuestos del año, conciliación), arma solo el Excel con fórmulas (te avisa en una línea abajo del cálculo, con su botón) y el botón Excel de la respuesta baja ese: la primera hoja es el resumen con cada resultado, su % y una gráfica; luego una hoja de datos (en amarillo; si cambias uno, todo se recalcula) y una hoja por cálculo (IVA, ISR, nómina, IMSS, INFONAVIT, ISN), con sus tablas en otra hoja. Pídele «mes por mes» y cada hoja va de enero a diciembre con su total. Para el costo de trabajadores usa la calculadora de nómina del sistema: incluye siempre lo que la ley obliga (aguinaldo, vacaciones y prima vacacional) aunque no lo digas, muestra el salario base de cotización y el IMSS por ramo, y solo suma puntualidad, despensa, bonos u horas extra si se los dices. La proyección anual se muestra en anual y al final te ofrece el mes por mes. Su Excel es un papel de trabajo: datos en amarillo (salario, trabajadores, prima de riesgo, UMA), lo gravado y exento, el SBC, el ISR, el IMSS, el INFONAVIT, el ISN y el costo, todo con fórmulas; abre los meses con el «+» y escribe lo que de verdad pagaste (las horas extra de marzo, un bono) y todo se recalcula. Si preguntas por el año siguiente o por una reforma, busca también los decretos ya publicados que aún no están en el texto de la ley (p. ej. el RESICO de 2027). Con un caso («si una persona física RESICO con trabajadores…») junta todas las leyes que le aplican, aunque no las menciones, y calcula los recargos de lo que se pagó tarde con la calculadora del sistema. Pregúntale por tus proveedores («¿a quién le compro más?», «¿le compro caro?», «¿cuál me conviene?», «revisa el contrato de mi proveedor», «me ofrece 2 % por pronto pago, ¿me conviene?»): usa tus compras y pagos, la lista 69-B del SAT y precios públicos, y te dice de dónde sale cada dato. También puede buscarte novedades de tus bancos y comparar cuentas, tarjetas o terminales con tu uso real (movimientos, comisiones, saldo), con datos oficiales del banco, CONDUSEF y Banxico; es una comparación, no una asesoría financiera: confirma las condiciones con el banco antes de contratar. En PDF, después del resumen va el formato formal para firmar (p. ej. el finiquito). En los listados, el renglón «Total» queda como suma.',
          'En el celular, la tecla Enter baja de renglón y mandas con la flecha; en la computadora, Enter manda y Shift+Enter baja de renglón. Si lo que escribes es largo, desliza dentro de la caja para ver el principio. Si sales del navegador mientras te contesta, la respuesta se termina igual y la ves al volver.',
          'Arriba ves cómo vas (perfil, documentos del mes, constancia): toca una cifra para preguntarle por ella.',
          'Lo que le digas de tu negocio lo anota en tu perfil fiscal; abajo de su respuesta ves qué guardó.',
          'Si algo quedó mal, díselo o corrígelo en Perfil fiscal.',
          'Pregúntale qué dice la ley («¿puedo deducir mi coche?»): busca en las leyes fiscales vigentes y te contesta con los artículos al final, en «Fundamento».',
          'Pregúntale «¿qué clave uso para…?» o «¿está bien la clave de esta factura que me llegó?»: busca la clave por lo que es el producto, revisa la clave, la unidad y la descripción de cada concepto y te avisa si algo no cuadra (en una recibida, te dice qué pedirle al proveedor). En «Toda la cartera» también: si no dices de qué cliente, busca la clave sin revisar la constancia de nadie.',
          'Pregúntale «¿un estacionamiento es servicio profesional, actividad empresarial o arrendamiento?» o «¿con qué actividad me inscribo si rento un local?»: además de la ley, te dice en qué tipo de ingreso lo pone el SAT en su simulador del cuestionario de actividades económicas y qué actividad del Anexo 6 le corresponde. Es la clasificación administrativa del SAT; la que obliga es la ley, y él lo aclara.',
          'Si le pides un cálculo, te lo muestra en una tabla paso por paso (concepto, operación e importe); en el teléfono la tabla se desliza de lado.',
          'Si le cuentas una situación (un proveedor, una carta del SAT, una devolución), también revisa cómo la han resuelto los tribunales y te dice qué conviene guardar.',
          'Pregúntale por tus cobros y pagos: «¿ya pagué la factura de Telmex?», «¿qué gastos de octubre no tienen factura?». Busca en tu información y te da fechas, importes y si falta la factura o el pago.',
          'Pregúntale con tus palabras «¿cuánto gasté de gasolina este mes?» o «compré un refrigerador, ¿es deducible?»: con tu giro y tu régimen te dice qué es eso para ti (mercancía que revendes, inversión, gasto o gasto personal), te suma lo que llevas y cuánto no tiene factura, y solo te pregunta lo que de verdad le falta.',
          'Pregúntale por qué un gasto no se dedujo: te explica el motivo con su artículo y, si se puede, cómo corregirlo.',
          'También te dice qué leyes estatales y reglamentos de tu municipio te aplican por tu giro. Puede consultar, pero no cambia tu contabilidad: eso lo hace el despacho.',
          'Si tu pregunta depende del municipio (predial, licencia, anuncios, protección civil) y no lo sabe, te pregunta tu municipio y estado; no lo adivina. Si no tenemos el reglamento que hace falta, te dice cuál es y te pide que lo busques en internet y se lo pases: mándale el PDF con el clip (elige «Ley o reglamento») y él lo pasa a «Mis leyes», o súbelo tú ahí. En cuanto se lee (unos minutos), te contesta con el artículo. Si prefieres seguir sin él, te contesta lo demás y te recuerda que lo municipal queda pendiente.',
          'Si algo quedó mal, pídeselo: te propone el texto y, si le dices que sí, le deja la solicitud al despacho. Ahí mismo ves la respuesta y lo que el despacho te ha pedido; cuando lo subas, díselo y lo marca como atendido.',
        ],
        nota: 'Es orientación general hecha con IA y puede equivocarse: las decisiones fiscales las revisa tu contador.',
      },
      {
        titulo: 'La cartera del despacho',
        icono: 'bi-grid-3x3-gap',
        ruta: '/cartera',
        permisos: ['AuxiliarContable.Organizaciones && AbpIdentity.Roles'],
        texto: [
          'Solo la ve el despacho; el auxiliar llega a cada cliente desde la Mesa de trabajo. Cartera muestra a todos los clientes del mes con un semáforo: urgente (sin RFC o sin estado de cuenta del mes), atención o al día.',
          'Cada tarjeta dice qué falta y lleva directo a su conciliación, documentos o perfil.',
          'El Owner ve además las métricas del despacho. Las flechas cambian de mes.',
        ],
      },
      {
        titulo: 'El asistente para el despacho',
        icono: 'bi-chat-dots',
        ruta: '/asistente',
        chat: true,
        permisos: ['AuxiliarContable.Organizaciones'],
        texto: [
          'Análisis normativo: pídele «hazme el análisis normativo de…» con la operación o «qué normativa le aplica a este cliente». Revisa el núcleo fiscal y las leyes que activa su perfil (también las estatales y municipales) y te entrega un informe con lo que aplica, lo descartado y por qué, las preguntas abiertas y su fundamento; te ofrece bajarlo en Word o PDF para el expediente.',
          'En «Asistente» abre «Toda la cartera» con el semáforo del mes. Ahí el equipo (auxiliar, administrador, despacho) le pide lo que sea de cualquier cliente diciendo cuál («¿cómo va la conciliación de octubre de Panadería Lupita?», «guárdale su régimen a Taller Pepe»): no hace falta elegirlo antes. También puedes mandarle ahí con el clip la constancia de situación fiscal (llena el perfil igual que en el chat del cliente), sus facturas, el .zip o sus estados de cuenta: arriba de los archivos eliges de qué cliente son, y ya viene elegido el del que se está hablando (por ejemplo, el que acabas de dar de alta). Para platicar solo de uno, toca la pastilla de arriba y cambia a ese cliente: queda siempre a la vista con quién estás platicando.',
          'Al despacho le baja las facturas del SAT con la e.firma guardada del cliente («descarga las facturas de noviembre», «¿ya bajaron?») y trae solas las de meses anteriores que pagan sus complementos de pago (eso también lo revisa el sistema cada día); la contraseña de la e.firma nunca va en el chat, se sube en Credenciales. Pídele tus datos en Excel, PDF, Word, PowerPoint o CSV («pásame mis gastos de octubre en Excel», «hazme una presentación con mis impuestos del año»): lo arma y abajo de su respuesta sale el botón para bajarlo. Cualquier respuesta con tabla trae además sus botones de Excel y PDF. Si la respuesta es un cálculo o una proyección (finiquito, retención, aguinaldo, nómina, impuestos del año, conciliación), arma solo el Excel con fórmulas (te avisa en una línea abajo del cálculo, con su botón) y el botón Excel de la respuesta baja ese: la primera hoja es el resumen con cada resultado, su % y una gráfica; luego una hoja de datos (en amarillo; si cambias uno, todo se recalcula) y una hoja por cálculo (IVA, ISR, nómina, IMSS, INFONAVIT, ISN), con sus tablas en otra hoja. Pídele «mes por mes» y cada hoja va de enero a diciembre con su total. Para el costo de trabajadores usa la calculadora de nómina del sistema: incluye siempre lo que la ley obliga (aguinaldo, vacaciones y prima vacacional) aunque no lo digas, muestra el salario base de cotización y el IMSS por ramo, y solo suma puntualidad, despensa, bonos u horas extra si se los dices. La proyección anual se muestra en anual y al final te ofrece el mes por mes. Su Excel es un papel de trabajo: datos en amarillo (salario, trabajadores, prima de riesgo, UMA), lo gravado y exento, el SBC, el ISR, el IMSS, el INFONAVIT, el ISN y el costo, todo con fórmulas; abre los meses con el «+» y escribe lo que de verdad pagaste (las horas extra de marzo, un bono) y todo se recalcula. Si preguntas por el año siguiente o por una reforma, busca también los decretos ya publicados que aún no están en el texto de la ley (p. ej. el RESICO de 2027). Con un caso («si una persona física RESICO con trabajadores…») junta todas las leyes que le aplican, aunque no las menciones, y calcula los recargos de lo que se pagó tarde con la calculadora del sistema. Pregúntale por tus proveedores («¿a quién le compro más?», «¿le compro caro?», «¿cuál me conviene?», «revisa el contrato de mi proveedor», «me ofrece 2 % por pronto pago, ¿me conviene?»): usa tus compras y pagos, la lista 69-B del SAT y precios públicos, y te dice de dónde sale cada dato. También puede buscarte novedades de tus bancos y comparar cuentas, tarjetas o terminales con tu uso real (movimientos, comisiones, saldo), con datos oficiales del banco, CONDUSEF y Banxico; es una comparación, no una asesoría financiera: confirma las condiciones con el banco antes de contratar. En PDF, después del resumen va el formato formal para firmar (p. ej. el finiquito). En los listados, el renglón «Total» queda como suma.',
          'Pídele un resumen del perfil, qué falta o un borrador de mensaje para el cliente (no lo envía: lo copias tú).',
          'Pídele «¿qué falta conciliar de octubre?»: cruza sus estados de cuenta con sus facturas y te dice qué depósitos y pagos no tienen factura.',
          'Pregúntale por la ley (deducciones, plazos, tasas): contesta citando ley y artículo.',
          'Cuéntale una operación que el cliente piensa hacer: arma lo que la ley pide revisar para su perfil (leyes que se activan, preguntas obligatorias, artículos) y te orienta.',
          'En el chat de un cliente busca sus operaciones («¿ya se pagó la factura X?») y explica por qué un gasto no se dedujo, con el motivo y el artículo que dejó el cálculo.',
          'También lee las pólizas y el pago provisional guardados del mes («¿cómo va el ISR de octubre?», «la póliza de Telmex»). Todavía no corrige desde el chat: te dice qué y dónde corregir.',
          'Solicitudes: en el chat de un cliente pídele que le solicite un documento o un dato (le queda pendiente al cliente) o atiende lo que el cliente pidió; en «Toda la cartera» pregúntale «¿qué nos han pedido?» y te da lo pendiente de todos, lo más viejo primero.',
          'Lo que guarde a partir de lo que le digas queda como «Del despacho». Cada quien tiene su propia conversación.',
        ],
      },
    ],
  },
  {
    titulo: 'Documentos',
    temas: [
      {
        titulo: 'Mi información: facturas, dinero y control interno',
        icono: 'bi-folder2-open',
        ruta: '/mi-informacion/facturas',
        salvoPermisos: ['AuxiliarContable.Organizaciones'],
        pasos: [
          'Abre «Mi información». Tiene cuatro pestañas: Facturas, Dinero, Control interno y Todo.',
          '«Facturas»: sube el XML de tus facturas (y su PDF si lo tienes), o cambia a «Pedir factura» para que el despacho te la timbre.',
          '«Dinero»: estados de cuenta y comprobantes de transferencias; o cambia a «Efectivo y crédito» para lo que no pasa por el banco.',
          '«Control interno»: tickets, notas de venta o compra y comprobantes internos.',
          'Al subir algo te preguntamos por las otras dos partes de esa operación: el UUID de su factura, la referencia o folio de la transferencia (o si fue en efectivo o a crédito) y su ticket o nota. Si no lo tienes, dilo («no se facturó», «no tengo la referencia»); si no lo sabes ahorita, déjalo para después.',
          '«Todo»: cada operación del mes con tres círculos (factura · transacción · control interno). Verde es amarrada, ámbar es «no hay» y gris es pendiente. Las más completas van primero; toca una para completarla o juntarla con otra.',
          'En «Facturas», elige un mes y pulsa «Ver clasificadas»: tus facturas emitidas y recibidas por tipo, las PPD por definir, las inversiones y qué es cada compra para tu giro.',
          '¿Quedó en otro mes? Toca el calendario junto al documento y cámbialo.',
          'Navega por año y mes, o busca por el nombre del archivo.',
        ],
        nota: 'Si subes el mismo archivo dos veces no se duplica. Todo se guarda cifrado.',
      },
      {
        titulo: 'Impuestos por pagar: cada contribución con su cálculo',
        icono: 'bi-cash-coin',
        ruta: '/impuestos',
        pasos: [
          'Abre «Impuestos por pagar» y elige el cliente, el mes y el año. Arriba ves el total a pagar, cuánto es federal, cuánto estatal y si hay saldo a favor.',
          'Abajo, solo las contribuciones que te aplican, agrupadas: impuestos propios (ISR, IVA, IEPS), retenciones que enteras, seguridad social (IMSS, INFONAVIT) y estatales (impuesto sobre nómina…). Cada una dice si está por pagar, vencida o pagada, y su fecha límite.',
          'Toca una y sale su cálculo renglón por renglón, con su fundamento; abajo, lo que falta de meses anteriores con actualización y recargos, los pagos registrados y las notas.',
          'Los renglones con flecha se abren. Por ejemplo, Ingresos se separa en cobrados (de contado PUE, a crédito PPD con complemento de pago, cobros parciales, notas de crédito), por cobrar y los que no cuentan; Deducciones, en autorizadas (por uso del CFDI: mercancía, gastos en general, inversiones, nómina…), no autorizadas por motivo (un requisito que se puede corregir, no deducibles por ley, personales…) y pendientes (a crédito sin pagar, pagadas en parte); el IVA cobrado, por tasa.',
          'Puedes ver el acumulado del año (como se calcula el pago provisional) o solo el mes. Toca una clase para ver sus facturas y una factura para ver cuánto contó, por qué, cómo corregirlo si se puede, y su soporte: la transacción y el control interno, con sus archivos.',
          'Se navega como app: «Regresar», el camino de arriba y el «atrás» del celular.',
        ],
        nota: 'Se recalcula solo con lo que subes; si dice «Recalculando…», espera un momento y se actualiza.',
      },
      {
        titulo: 'Carpeta del mes: tu registrador para imprimir',
        icono: 'bi-folder2-open',
        ruta: '/carpeta',
        pasos: [
          'Abre «Carpeta del mes» en el menú y elige el cliente, el mes y el año.',
          'Ves tu carpeta registrador: el lomo con tu nombre y el mes, y al tocarla se abre y enseña el índice con sus separadores de color: estados de cuenta, ingresos, egresos y pendientes, con cuántos hay y por cuánto.',
          'Pulsa «Hojear» (o «Hojear la carpeta» en el índice) para verla hoja por hoja dentro de la carpeta: las hojas se voltean como en un libro con las flechas, deslizando el dedo o con las flechas del teclado. Toca una pestaña de color para saltar a esa sección y «Más grande» para leer mejor.',
          'Pulsa «Descargar carpeta (PDF, carta)» para bajarla en hojas tamaño carta (21.6 × 27.9 cm) e imprimirla. Lleva, en este orden: la portada; los estados de cuenta del mes; el separador de INGRESOS y cada cobro del día 1 al último; el separador de EGRESOS y cada pago igual; y al final lo que falta por conciliar.',
          'La portada trae el mes, el cliente, un resumen por sección (cuántos y por cuánto) y el contenido con la hoja donde empieza cada sección.',
          'Cada operación lleva su factura (el PDF si lo subiste; si solo está el XML, una hoja con sus datos), su ticket o comprobante tal cual lo subiste y una ficha de la transacción con la captura original en medio y si ya tiene factura, transacción y ticket.',
          'Se arma con lo que hay al momento de bajarla: conforme subes documentos, la carpeta va quedando completa. Así no hace falta ir a dejarla en persona.',
        ],
        nota: 'Las fotos de tickets y capturas se enderezan y se les ajusta el contraste y la nitidez para imprimir (si estaban borrosas, más); la hoja lo dice y el original queda intacto en la bóveda. Lo que no se lee no se inventa. La ficha de la transacción es un formato del despacho, no un comprobante del banco. Si un PDF viene protegido o una imagen no se puede leer, sale una hoja que lo dice y el original queda en la bóveda.',
      },
      {
        titulo: 'Mi negocio: platícame de tu negocio, proveedores, clientes y más',
        icono: 'bi-shop',
        ruta: '/mi-negocio',
        pasos: [
          'Abre «Mi negocio» en el menú y, si llevas varios clientes, elige cuál.',
          'En «Platícame de tu negocio» escribe con tus palabras a qué te dedicas, qué vendes, a quién, cómo te pagan, si tienes local o trabajadores y qué planes tienes. Al lado hay ideas para empezar. Pulsa «Guardar».',
          'El asistente lo lee cada vez que le preguntas algo, para que sus consejos le queden a tu negocio y no te pregunte lo que ya contaste. Si en la plática le cuentas algo nuevo de tu negocio, él mismo lo anota aquí y te avisa.',
          'Lo puedes cambiar cuando quieras; si lo borras todo y guardas, el asistente deja de tenerlo. Si escribes que es una asociación o entidad sin fines de lucro, «Estados financieros» te enseña los estados de una no lucrativa.',
          'Caben hasta 8,000 caracteres. Debajo está «Más sobre mí»: pulsa «Agregar más sobre mí» y elige de qué quieres platicar (acreedores, préstamos, socios, vehículos, servicios, seguros…), clasificado como en tus estados financieros: situación financiera (activo, pasivo, capital) y resultado integral (ingresos, costos y gastos). Usa el buscador o abre «Más cuentas del catálogo del SAT» para cualquier otra cuenta.',
          'Si no está en la lista, pulsa «Nuevo», ponle un título y cuéntalo. Lo revisamos solos en un momento: abajo te dice qué es, en qué estado financiero y cuenta va y qué documentos se esperan al conciliar. Eso queda en la memoria de tu negocio y el asistente lo usa para responderte más a fondo.',
          'Las demás pestañas son de la operación del negocio: «Proveedores», «Clientes», «Precios», «Bancos», «Inventarios» y «Rentas» (abajo se explica cada una). Arriba de cada una (menos Precios) está «Platícame de tus proveedores» (o clientes, inventarios, bancos, rentas): pulsa «Agregar proveedor» y escribe su nombre, su RFC si lo sabes y cómo le compras; agrega uno por uno los que quieras. Con el lápiz lo cambias y con el bote lo quitas.',
          'No hace falta el nombre exacto: si escribes «Alcatraces», lo buscamos en tus facturas aunque digan «LOS ALCATRACES SA DE CV» y te decimos «En tus facturas: …» con su RFC, cuántas facturas y cuánto. Pulsa «Sí, es él» para dejarlo amarrado. Si hay varios parecidos, te pregunta cuál es. Si tienes la constancia de situación fiscal del proveedor, súbela en el formulario y llenamos su nombre y RFC (el archivo no se guarda).',
        ],
        nota: 'Lo escribe el cliente o el despacho. No pongas contraseñas, tarjetas, CLABE ni números de cuenta: si escribes un número largo, no se guarda.',
      },
      {
        titulo: 'Estados financieros (y las pestañas de Mi negocio)',
        icono: 'bi-diagram-3',
        ruta: '/estados-financieros',
        pasos: [
          'Abre «Estados financieros» en el menú y elige el cliente y el mes. Solo salen los estados financieros básicos que le tocan y sus notas: si es un negocio, «Situación financiera», «Resultado integral», «Cambios en el capital contable» y «Flujos de efectivo»; si es una entidad sin fines de lucro (régimen 603 o así lo dice en «Mi negocio»), «Situación financiera», «Actividades» y «Flujos de efectivo». Arriba dice cuál es y por qué. Cada estado lleva su encabezado formal: el nombre, el estado, la fecha (situación financiera) o el periodo (los demás) y «cifras en pesos mexicanos»; justo debajo sale el estado con sus renglones que se abren, y al pie los avisos, de qué catálogo salen las cuentas y las NIF que lo rigen.',
          'La pestaña «Paquete para entregar» dice qué lleva el paquete (portada, los estados que le tocan con su comparativo, las notas y el espacio para firmas), si falta algo por completar en las notas y qué conviene revisar antes de entregar; ahí están «Descargar PDF» y «Descargar Word».',
          'Proveedores, clientes, precios, bancos, inventarios y rentas ya no están aquí: están en «Mi negocio». Lo que se explica de ellos más abajo aplica allá.',
          '«Situación financiera» abre con tres tarjetas: Activo = Pasivo + Capital al cierre del mes (con lo de antes) y si cuadra. Se navega como una app: toca una tarjeta y entra su pantalla; arriba siempre está «Regresar» y el camino que llevas (cada parte se toca para volver ahí); el «atrás» del celular o del navegador también regresa.',
          'El camino completo: Activo → sus NIF (por ejemplo C-1 Efectivo) con «¿Qué dice la NIF?» → lo que la forma (Caja, Bancos…) → sus cuentas (cada banco) → el auxiliar de la cuenta (sus movimientos) → la póliza completa de un movimiento (todos sus renglones, sumas iguales y el renglón que escogiste resaltado; toca otro renglón para ir al auxiliar de esa cuenta) → «Ver con qué se hizo esta póliza»: la factura (con sus datos), la transacción y el control interno, cada una con su archivo para abrirlo, o qué es si no salió de una operación (nómina, cierre).',
          'En los demás estados (resultado integral, cambios en el capital, flujos, actividades) cada cuenta abre ese mismo auxiliar, y de ahí la póliza y su soporte.',
          'El balance está ordenado por las Normas de Información Financiera: activo, pasivo y capital a corto y largo plazo (NIF B-6) y, dentro, cada NIF de la serie C con sus cuentas (por ejemplo C-1 Efectivo, C-4 Inventarios, C-19 Instrumentos financieros por pagar). Junto a cada una ves las de la serie D que también la afectan (ingresos, impuestos, arrendamientos…) y, si tu actividad lo pide, las de la serie E. «¿Qué dice la NIF?» abre un resumen con su párrafo.',
          'Si subiste tu catálogo de cuentas, ves tus números y nombres de cuenta (con el código agrupador del SAT al lado); si no, el catálogo genérico del SAT.',
          'La pestaña «Resultado integral» (el estado de resultados) trae cuánto ganaste, con la estructura de la NIF B-3: ventas netas, menos el costo de ventas (utilidad bruta), menos los gastos generales, otros ingresos y gastos (utilidad de operación), el resultado integral de financiamiento (intereses, comisiones, tipo de cambio), los impuestos a la utilidad y la utilidad neta. Ves el acumulado de enero al mes, solo el mes y qué porcentaje de tus ventas es cada renglón. Toca un renglón para ver sus NIF, su resumen y sus cuentas; toca una cuenta para ver sus pólizas. La utilidad neta acumulada es la misma que el «resultado del ejercicio» del balance.',
          'La pestaña «Flujos de efectivo» trae, con la NIF B-2, de dónde vino y a dónde se fue el dinero de caja y bancos: cuánto tenías al inicio; lo que generó o consumió la operación (cobros a clientes, pagos a proveedores, a empleados e impuestos); lo que invertiste en activo fijo o inversiones; lo que te prestaron o pagaste de préstamos e intereses y lo que aportaron o retiraron los dueños; y cuánto tienes al final. Toca una actividad para ver sus conceptos y un concepto para ver sus pólizas. Abajo, el método indirecto explica por qué tu utilidad no es igual a tu dinero (clientes que no han pagado, inventario, proveedores, depreciación).',
          'La pestaña «Cambios en el capital contable» explica, con la NIF B-4, cómo pasó el capital de lo que había al inicio a lo que hay al cierre, por cada rubro (capital social, aportaciones para futuros aumentos, prima, reservas, resultados acumulados y otros resultados integrales): los ajustes de años anteriores, lo que aportaron o se llevaron los dueños (aportaciones, reembolsos y dividendos, por separado), las capitalizaciones, las reservas y el resultado integral. Los saldos finales son el capital del balance. Toca un renglón para verlo por rubro y sus pólizas; abajo está el cuadro completo por rubro. Avisa si falta la reserva legal (LGSM, artículo 20), si las pérdidas llegan a dos terceras partes del capital social (artículo 229) o si las aportaciones para futuros aumentos no cumplen la NIF C-11 para ser capital.',
          'La pestaña «Actividades» sale solo a las entidades sin fines de lucro; es para asociaciones y fundaciones (personas morales con fines no lucrativos): con la NIF B-16 sustituye al estado de resultados y al de cambios en el capital. Por cada tipo de patrimonio (no restringido, restringido temporalmente y permanentemente) muestra los ingresos con los donativos aparte, las aportaciones de patrocinadores, las reclasificaciones (lo que se liberó de una restricción), los gastos y el cambio neto; el patrimonio final es el del balance. Como el catálogo del SAT no distingue el patrimonio restringido, con «Restricciones de los donantes y gastos de programas» el despacho dice qué cuentas lo son y qué gastos son de servicios por programas (así los gastos salen por función, como recomienda la norma; si no, por naturaleza). También se le puede decir al asistente. Para una no lucrativa, las notas hablan del patrimonio y el paquete en PDF o Word lleva situación financiera, actividades y flujos. Cada renglón trae «antes»: los mismos meses del año anterior (NIF B-9), calculados con las restricciones y gastos de programas de hoy.',
          'Los cuatro estados vienen comparados con el periodo anterior («antes»): el balance contra el cierre del año pasado (o contra los saldos de apertura si son de enero) y los demás contra los mismos meses del año pasado. La pestaña «Notas» arma las notas a los estados financieros con esos números: bases de preparación, políticas contables de cada NIF que aparece, la integración de cada rubro del balance con su comparativo, el capital, el resultado, los impuestos a la utilidad, el flujo y los hechos posteriores. Lo marcado «Por completar» lo escribe el despacho (por ejemplo, la actividad, quién autorizó la emisión y la fórmula de costo de los inventarios) con «Escribir», o se lo dice al asistente; queda guardado en la nota. Lo que no cambia de un año a otro (la actividad, las políticas, las acciones) pasa al ejercicio siguiente marcado «revisa que siga vigente»; lo que es de cada ejercicio (la fecha de autorización, los dividendos por clase, la tasa efectiva y los hechos posteriores) se escribe cada año. Arriba se ve cuántos puntos faltan y se juntan los avisos que conviene resolver antes de entregar. «Descargar PDF» o «Descargar Word» arma el paquete para entregar: portada, los cuatro estados en hojas aparte con su comparativo, las notas con lo escrito y espacio para la firma del representante legal y de quien elaboró; lo que falte sale marcado «POR COMPLETAR». El Word sirve para darle el formato del despacho.',
          'Toca una NIF para ver sus rubros y cuentas; toca una cuenta para ver de quién es el saldo y sus pólizas; toca una póliza para ver la factura y su porqué.',
          'En Proveedores, toca uno para abrir su ficha: qué le compras (mercancía o materia prima, gasto, activo fijo), cuánto, qué parte es a crédito, en cuántos días le pagas, cuánto le debes por antigüedad (0-30, 31-60, 61-90 y más de 90 días), sus compras y pagos de los últimos 12 meses y si está en la lista 69-B del SAT.',
          'La pestaña «Proveedores» los ordena por compras del año y dice cuánto pesa cada uno en tus compras. Abajo, «Facturas que podrían estar repetidas» junta las de un mismo proveedor por el mismo importe (de $500 en adelante) con no más de 7 días de diferencia y folio distinto, de los últimos doce meses: revisa que no se paguen ni se deduzcan dos veces. «Pagos que se repiten cada mes» junta a los proveedores a los que en tres meses o más de los últimos doce les pagaste casi lo mismo (no más de 10 % arriba o abajo del importe típico, desde $500 al mes): suelen ser un contrato, y conviene tenerlo por escrito.',
          'Arriba de «Proveedores» y de «Clientes» está «Qué tanto dependes»: un índice de 0 a 10,000 (Herfindahl) que sube cuando pocos se llevan casi todo. Hasta 1,500 es dependencia baja, hasta 2,500 moderada y más, alta; también dice a cuántos del mismo tamaño equivale, cuánto pesa el principal y los cinco principales. Cada uno lleva una letra: A son los que juntan el primer 80 % del importe, B el siguiente 15 % y C el resto. En clientes, el público en general queda fuera del índice porque son muchos compradores. Si el principal pasa del 30 %, aparece un aviso.',
          'Lo que se queda a deber se acomoda por lo que se compró, no por quién lo vende: la mercancía y la materia prima van a «Proveedores» (201); los gastos, servicios e inversiones a crédito, a «Acreedores diversos» (205). Una factura con las dos cosas se reparte, y su pago cancela igual. En la ficha de cada proveedor se ve todo lo que le debes, esté en una cuenta o en la otra.',
          'La pestaña «Permisos» dice qué licencias, permisos y trámites le tocan a tu negocio en Morelos (los 36 municipios): licencia de funcionamiento, protección civil, uso de suelo, ecología, sanitario y licencia de alcohol, con su costo en UMA y en pesos y el artículo de la Ley de Ingresos 2026 de tu municipio; y lo del estado (programa interno de protección civil, simulacros, impacto ambiental, impuestos estatales). El municipio sale de tu domicilio fiscal y el giro de la actividad de tu constancia; si no es, elige otro. La licencia sin alcohol casi nunca tiene cuota, pero es obligatoria.',
          'Arriba de «Permisos» está «Tu calendario de permisos»: agrega cada licencia o permiso con su folio, la fecha en que vence y la foto o el PDF (va a tus documentos). Si lo sube el cliente, el despacho lo revisa y lo confirma; si lo captura el despacho, queda confirmado. Te avisamos en la campanita 60 y 30 días antes de que venza, lo que ya venció, el 1 de enero los refrendos del primer bimestre y, si compras cerveza o licor y no hay licencia vigente, desde marzo. Una multa o un sello se registra con la fecha en que te notificaron: hay 15 días para el recurso. También se lo puedes decir al asistente («mi licencia vence el 31 de marzo»).',
          'La pestaña «Riesgos» junta en un semáforo lo que miden las demás: liquidez a 13 semanas, capacidad de pago, qué tanto dependes de un cliente o un proveedor, tipo de cambio, lista 69-B, cobranza vencida, pagos atrasados, facturas que podrían estar repetidas, seguros y pagos que se repiten sin contrato. Rojo es atender ya, ámbar vigilar y verde bien; cada uno dice la señal, qué hacer y te lleva al detalle. Los límites de cada color son de método y se ajustan con el tiempo.',
          'La pestaña «Bancos» trae tu dinero en caja y bancos, para cuántos días te alcanza al ritmo en que sale, las entradas y salidas de cada mes, a dónde se va (proveedores, nómina, impuestos, gastos…) y de dónde viene, las comisiones bancarias, lo que debes y lo que te deben. Si ya se conciliaron tus estados de cuenta, ves cada cuenta con su saldo y los movimientos que no tienen factura.',
          'En «Bancos» está «Tu dinero en las próximas 13 semanas»: parte de lo que tienes en caja y bancos y repite el ritmo de entradas y salidas de tus últimos tres meses, semana por semana; la segunda columna supone que tu cliente principal te compra la mitad. Si en alguna semana el saldo queda negativo te avisa con tiempo. No es un pronóstico de ventas: un cobro o un pago grande fuera de lo normal lo mueve.',
          'Abajo, «¿Cuánto crédito aguantas?» toma lo que deja tu operación al mes (utilidad de operación promedio del año) y la divide entre la cobertura (1.25 de referencia; cada banco pide la suya). Escribe la tasa y el plazo para ver lo más que podrías pedir, y el monto para ver cuánto pagarías al mes y en cuánto quedaría tu cobertura. Pon también lo que ya pagas de otros créditos. Nada se guarda.',
          'En «Bancos» está «Seguros que pagas»: de tus facturas recibidas de los últimos doce meses, los seguros por ramo (daños, autos, carga, interrupción del negocio, fidelidad, responsabilidad civil, vida, gastos médicos…) y aseguradora, cuánto pagaste y cuándo fue el último pago. La factura no dice cuánto cubre la póliza ni hasta cuándo: eso viene en la carátula.',
          'En «Bancos», si alguna de tus facturas de los últimos doce meses fue en dólares u otra moneda, aparece «Moneda extranjera»: qué parte de tus compras y ventas fue en esa moneda, el tipo de cambio promedio y cuánto te cambiaría el margen si esa moneda sube 10 % (en rojo si te encarece, en verde si te favorece).',
          'La pestaña «Rentas» trae a quién le rentas tu local u oficina: cuánto pagas al mes, cuánto subió en el año, los meses que no tienen renta registrada (falta la factura), el depósito en garantía, lo que le debes y, si tu empresa es persona moral y el arrendador persona física, si le retuviste bien el ISR y el IVA. Puedes subir tu contrato y preguntarle al asistente si te conviene.',
          'Si la renta no se ve o se ve incompleta, toca «Dime quién es tu arrendador o si no pagas renta» (o díselo al asistente): su RFC, el local o sucursal que te renta, si es de tu familia, tu socio o empresa de tu grupo, y en qué cuenta registras la renta. Si el local es tuyo, está en tu casa o te lo prestan, dilo también. Con un socio o empresa de tu grupo la renta debe ser a valor de mercado y documentarse (partes relacionadas).',
          'La pestaña «Inventarios» trae cuánto tienes en mercancía (cuenta 115) y en qué subcuentas, lo que entró y salió cada mes, en cuántos días se vende (rotación), tu margen bruto y el ciclo del dinero: los días que tu dinero pasa en bodega más los que tardan en pagarte, menos los que tardas en pagar. De tus facturas, cada producto que compras y vendes con su costo, precio, margen y lo que quedaría; marca lo que lleva más de 90 días sin venderse.',
          'La pestaña «Clientes» trae a quién le vendes: cuánto, qué peso tiene en tus ventas, qué parte es a crédito, en cuántos días te paga, cuánto te debe y cuánto lleva más de 90 días (cartera vencida). Toca uno para ver su ficha, sus ventas y cobros por mes y qué le vendes a qué precio. En el balance, la cuenta «Clientes» te lleva a la misma ficha.',
          'En «Clientes», «Ventas a gobierno» dice qué parte de tus ventas del año es a gobierno (federal, estatal, municipal o paraestatal como Pemex o CFE) y en cuántos días te paga de verdad contra lo que marca la ley: 17 días hábiles en adquisiciones (LAASSP art. 73) o 20 días naturales en obra pública (LOPSRM art. 54). Lo reconocemos por el nombre del cliente; si alguno no es gobierno o falta uno, ábrelo y elige en «¿Es gobierno?».',
          'En «Clientes», «Tus ventas sin inflación» compara lo que facturaste en los últimos doce meses contra los doce anteriores, ya sin la inflación (INPC de Banxico): vender 10 % más con 5 % de inflación es crecer 5 %; vender lo mismo es bajar. Más de 3 % real es crecer, menos de −3 % es caer y en medio, estancado. Necesita al menos 9 meses con facturas en cada año.',
          'La pestaña «Precios» trae cada producto que compras (de los conceptos de tus facturas): su precio por unidad sin IVA, cuánto subió en el año, qué proveedor te lo da más barato y cuánto habrías ahorrado con él. Si al menos cinco clientes del despacho compran lo mismo y ninguno compra más de la mitad del total, te dice si pagas más o menos que ellos, sin decir quiénes son ni dar datos que permitan adivinarlo. Con «Lo que vendo» ves tus precios de venta y a cuánto se lo das a cada cliente.',
        ],
        nota: 'Todo sale de las pólizas que genera el despacho: si falta un mes o los saldos de apertura, te lo avisa. La lista 69-B es la que publica el SAT y se revisa cada día.',
      },
      {
        titulo: 'Nómina',
        icono: 'bi-person-badge',
        ruta: '/nomina',
        pasos: [
          'En el menú, «Nómina» (va después de Estados financieros). Ves a tus trabajadores activos y dados de baja, con su salario diario y su alta en el IMSS.',
          'Abajo, cada periodo del año (semana, quincena o mes): toca uno para ver las incidencias, el cálculo de cada trabajador (ISR con subsidio, cuotas del IMSS, INFONAVIT, el neto) y descargar sus recibos.',
          'También ves los avisos al IMSS (altas, cambios de salario y bajas) y si ya se presentaron, y la suma de las cuotas del mes para cotejar con lo que pagas.',
          'Las faltas, horas extra o incapacidades del periodo mándaselas al despacho por el asistente o súbelas en «Mi información»: el despacho las captura y calcula.',
        ],
        nota: 'Tú consultas; capturar, calcular y presentar al IMSS lo hace el despacho.',
      },
      {
        titulo: 'Mesa de trabajo',
        icono: 'bi-stars',
        ruta: '/mesa',
        permisos: ['AuxiliarContable.Organizaciones'],
        pasos: [
          'Elige al cliente y el mes: ves todas sus operaciones, completas o no, con sus tres círculos (factura · transacción · control interno).',
          '«Descargar respaldo del mes (Excel)», junto al mes: el respaldo del despacho en un Excel formulado como papel de trabajo. Trae el índice, las pólizas del mes con sus sumas iguales, el auxiliar de cada cuenta (saldo inicial, movimientos y saldo final, leídos de las pólizas con fórmulas), la balanza de comprobación (de los auxiliares; las cuentas de resultados traen lo del ejercicio y lo de años anteriores va a la 304), los estados financieros calculados desde la balanza (resultado integral del mes y acumulado, y situación financiera con «Activo = Pasivo + Capital»), las notas, y la conciliación bancaria de cada estado de cuenta (su cuadre, sus movimientos y la diferencia contra los bancos de la balanza; el número de cuenta va con solo sus últimos 4 dígitos). También trae la DIOT (un renglón por proveedor con totales por fórmula contra los del cálculo, y lo que no entra y por qué) y el papel de trabajo del ISR y el IVA con sus fórmulas y fundamento. Si corriges una cifra en una póliza, se recalcula todo lo que depende de ella y cada hoja te dice si deja de cuadrar. Sale igual si el cliente subió todo día a día o tú lo cargaste al cierre.',
          '«Todo el mes (.zip)»: el Excel del respaldo, los XML de la contabilidad electrónica (catálogo, balanza y pólizas, revisados contra el XSD del SAT), el archivo de carga de la DIOT, los estados financieros en PDF y un LEEME con lo que trae y lo que no se pudo armar. Es el respaldo del despacho de ese mes.',
          '«Impuestos al día»: el ISR y el IVA a pagar del mes, según el régimen del perfil fiscal. Se recalculan solos 10 minutos después de la última factura que entre (lo que sube el cliente, lo que baja el Descargador 1 o lo que factura el despacho), cada noche a las 12 y cuando pulsas «Actualizar ahora». «Declaración anual»: «Calcular la anual» saca el ISR del ejercicio con las facturas del año (persona física art. 152 con deducciones personales, RESICO art. 113-F o persona moral art. 9 con el coeficiente de utilidad para el año siguiente), menos los pagos provisionales y las retenciones; captura antes lo que no viene en las facturas (PTU, pérdidas, UMA, inventarios). Los sueldos salen solos de los recibos de nómina timbrados donde el cliente es el trabajador, y lo retenido por plataformas, bancos (intereses) y sociedades (dividendos) de sus CFDI de retenciones: súbelos como facturas en la bóveda; se acomodan en el último mes de su periodo. «Nómina» (menú): da de alta a los trabajadores de cada cliente (salario diario, ingreso, crédito INFONAVIT o FONACOT) y crea cada periodo (semanal, catorcenal, quincenal o mensual); captura las incidencias (faltas, incapacidades, horas extra, domingos, descansos y festivos trabajados, aguinaldo, prima vacacional) y «Calcular la nómina» da por trabajador lo gravado y lo exento, el ISR con el subsidio 2026, el SDI y el SBC, las cuotas del IMSS por ramo (obrero y patrón), INFONAVIT, el neto, el impuesto sobre nóminas del estado y la póliza. «Avisos al IMSS»: las altas, modificaciones de salario y bajas se registran solas; «Descargar archivos del IDSE» los arma con el formato del IMSS (168 posiciones) para subirlos, y «Ya los presenté» los quita de lo pendiente. «Recibos para timbrar» da un .zip con el CFDI 4.0 de nómina de cada trabajador, sin sello, validado contra el XSD del SAT, para que tu PAC lo selle y timbre. «Cuotas del mes» suma las del IMSS e INFONAVIT de los periodos para cotejarlas con el SUA o el SIPARE. En el perfil fiscal del cliente pon su registro patronal, su prima de riesgo y la guía del IMSS; a cada trabajador, sus apellidos, CURP, NSS y código postal. «Interpretar con Claude» (en Operaciones): Claude lee juntos la factura (cada concepto con su clave SAT y su unidad, y quién es el proveedor), el ticket o nota y el estado de cuenta; primero dice qué es de verdad el objeto y si las fuentes coinciden, y luego qué es para el régimen y giro del cliente: deducible o no, inversión y su %, ingreso, IVA, la cuenta, el juicio contable, lo que pudo ser otra cosa, los requisitos fiscales que faltan y qué preguntarle al cliente. Lo hace en segundo plano (unas dos por minuto) y solo vuelve a preguntar si cambia alguna fuente; las pólizas usan su categoría cuando está segura y sus alertas entran a la revisión. Además, la revisión de las pólizas avisa de lo no deducible y de los requisitos que no se cumplen (restaurantes, obsequios, autos y su tope, efectivo, uso o régimen del receptor…) con el artículo según el régimen. «DIOT»: «Armar la DIOT» la saca de las facturas recibidas por flujo de pagos (las PPD en el mes de cada complemento): un renglón por proveedor con de dónde sale cada peso, lo que no entra y por qué, y el archivo de carga masiva para el SAT; vence el último día del mes siguiente y el RESICO está relevado. «Ver el cálculo renglón por renglón» enseña el ISR y el IVA del mes como en el papel de trabajo, con el artículo de cada renglón. A las personas morales ponles el coeficiente de utilidad en su perfil. A quien está en plataformas tecnológicas (625) contéstale en su perfil si paga con pago definitivo o con pagos provisionales y qué hace por la plataforma (la tasa); sin eso no se calcula su ISR. «Papel de trabajo (Excel)» lo arma con fórmulas y fundamento.',
          '«Descarga del SAT» → «Descarga Masiva con la e.firma del cliente»: con la e.firma guardada en Credenciales, «Pedir … al SAT» usa el servicio oficial (sin captcha ni robot); el SAT arma los paquetes en minutos u horas y la plataforma los baja sola, sin duplicar por UUID. Desde el día 3 de cada mes se pide sola la del mes anterior para el cliente que no mandó nada. Cada uso de la e.firma queda en su bitácora.',
          'De respaldo, el Descargador 1: si el cliente no entregó nada, marca «El cliente no entregó nada». Baja la orden (meses, emitidas y/o recibidas), ábrela en el Descargador 1 con «Orden de la plataforma…» e inicia sesión en el SAT con el RFC del cliente: lee el estatus de todo y baja solo lo que falta o está dañado. Sube aquí el paquete .zip que deja. El estatus de las facturas (vigente, cancelada, en proceso de cancelación) se revisa solo cada noche con el servicio público del SAT; «Revisar estatus en el SAT» lo hace en ese momento.',
          '«Analizar con Claude»: lee los tickets, notas, comprobantes y fotos que subió el cliente; saca fecha, importe, folio, referencia y UUID, dice qué es para su giro y completa la operación.',
          '«Amarrar el banco» (después de conciliar en «Cierre del mes»): cada movimiento se vuelve operación y se amarra por UUID, luego por importe y fecha, y lo que quede con Claude.',
          'Lo que Claude propone con duda aparece en «Claude sugiere»: acéptalo con «Sí, júntalas» o descártalo.',
          'Filtra por lo que falta (sin factura, sin transacción, sin control interno) y abre una operación para completarla.',
          '«Revisar y generar pólizas»: primero revisa que la información no traiga errores (pago distinto de la factura, PUE sin pago, efectivo de más de $2,000, ingreso sin factura, ticket de otro RFC, posible duplicado, gasto ajeno al giro). Lo que «detiene» no se contabiliza hasta que lo corrijas o pulses «Está bien, contabilízala».',
          'Pagos y costo de ventas: una factura de un mes anterior que se paga en este lleva su póliza de pago (y el IVA pasa a pagado). Captura el inventario final (analítico) o el costo de lo vendido (perpetuo) y vuelve a generar: sale la póliza de costo de ventas; el inventario final pasa como inicial al mes siguiente.',
          'Contabilidad al día: 10 minutos después de lo último que entra del mes (facturas, estados de cuenta, tickets, efectivo y crédito, cambios a las operaciones), la plataforma concilia el banco si cambiaron sus archivos, amarra lo seguro (por UUID y por regla; lo dudoso con Claude sigue siendo con «Amarrar el banco») y rehace las pólizas con el inventario que capturaste. Con eso el control interno del mes también queda al día. Arriba de las pólizas dice cuándo se puso al día y qué hizo; «Actualizar ahora» no espera. Un mes cerrado no se toca.',
          '«Balanza, estados financieros y contabilidad electrónica»: captura una vez los saldos de apertura (pega de Excel cuenta, deudor y acreedor); luego «Generar balanza, estados y XML» da la balanza acumulada del mes, el estado de resultados del ejercicio y el de situación financiera al cierre del mes (NIF B-3 y B-6, con sus razones financieras; si faltan saldos iniciales o el costo de lo vendido salen como preliminares); da clic en una cuenta de la balanza para ver su auxiliar del mes: saldo inicial, cada cargo y abono con su póliza y el saldo corrido y descarga el catálogo, la balanza y las pólizas en XML del SAT, validados contra su esquema, con la fecha en que vencen.',
          'Las cuentas dependen del tipo de empresa (comercial, servicios, fabricante, constructora) y del sistema de costos e inventarios: ponlos en el perfil fiscal del cliente. Abajo están las pólizas, la balanza del mes y lo pendiente para el cierre (costo de ventas, producción, depreciación).',
        ],
        nota: 'Lo que Claude ya leyó no se vuelve a mandar. Nunca escribe encima de lo que dijo el cliente: solo llena lo que falta.',
      },
      {
        titulo: 'La bóveda de cada cliente',
        icono: 'bi-folder2-open',
        ruta: '/mi-informacion/facturas',
        permisos: ['AuxiliarContable.Organizaciones'],
        texto: [
          'Elige al cliente: ves sus documentos por mes y por tipo, y sube cada cosa en su zona (facturas, estados de cuenta y dinero, control interno).',
          'Con un mes elegido, «Ver clasificadas» enseña sus facturas por categoría según su giro (el del perfil fiscal): mercancía, insumo, gasto, inversión o ajeno al giro.',
          'Un mes sin facturas o sin estado de cuenta es lo que hay que pedirle.',
        ],
      },
      {
        titulo: 'Cerrar el mes de un cliente',
        icono: 'bi-arrow-left-right',
        ruta: '/conciliacion',
        permisos: ['AuxiliarContable.Organizaciones'],
        pasos: [
          'En Cartera, cada cliente dice en qué va su mes: faltan documentos, por conciliar, con pendientes, listo para cerrar o cerrado. Tócalo para abrir su cierre.',
          'Faltan documentos: que estén el estado de cuenta (se acomoda solo en su mes) y las facturas XML, emitidas y recibidas.',
          'Pulsa «Conciliar»: cada cuenta dice si cuadra con el banco y cada movimiento qué factura le corresponde. La conciliación se guarda.',
          'En «Movimientos sin factura» di qué es cada uno (traspaso entre sus cuentas, real sin factura, factura por llegar, no lleva factura) o pregúntale al cliente.',
          'Arriba está «Lo que el cliente nos contó» (lo de «Mi negocio»: proveedores, clientes, lo nuevo con su revisión). Cuando un movimiento es de alguien que el cliente registró (por el RFC de su factura o porque su nombre sale en el concepto del banco), debajo aparece lo que contó de él. Es una pista: la conciliación la decides tú.',
          'En «Facturas que no cuadran», «Revisar facturas» junta cada factura con sus complementos de pago y notas de crédito y dice qué está mal (p. ej. un complemento que paga la factura PUE en vez de la PPD) para que se corrija con quien la timbró.',
          'Cuando todo está resuelto, «Cerrar el mes». Cerrado, nadie puede subir, mover ni borrar documentos de ese mes; si hace falta, «Reabrir el mes».',
        ],
        nota: 'Si llega un documento después de conciliar, el cierre pide volver a conciliar; lo que ya decidiste de cada movimiento se conserva. El cliente necesita su RFC en el perfil fiscal.',
      },
      {
        titulo: 'Contesta lo que te pregunta el despacho',
        icono: 'bi-chat-left-text',
        ruta: '/conciliacion',
        salvoPermisos: ['AuxiliarContable.Organizaciones'],
        pasos: [
          'Abre «Cierre del mes» y elige el mes: ves en qué va y qué falta.',
          'En «Movimientos sin factura», si el despacho te preguntó por alguno, escribe qué es y toca «Responder».',
          'Si te falta subir algo (el estado de cuenta o facturas), ahí mismo está el botón para ir a Documentos.',
        ],
      },
    ],
  },
  {
    titulo: 'Perfil fiscal',
    temas: [
      {
        titulo: 'Llena tu perfil con tu constancia',
        icono: 'bi-person-lines-fill',
        ruta: '/perfil-fiscal',
        salvoPermisos: ['AuxiliarContable.Organizaciones'],
        pasos: [
          'Descarga tu Constancia de Situación Fiscal (PDF) del portal del SAT. Que sea reciente: de los últimos 3 meses.',
          'Abre Perfil fiscal y toca «Subir mi constancia»: se guarda en tu expediente y se leen de ella tu RFC, nombre, código postal, regímenes, obligaciones y actividades.',
          'Revisa lo que dice «De tu constancia» y confírmalo (o toca «Confirmar todo»). Si algo está mal, corrígelo.',
          'Completa lo que la constancia no dice (a qué te dedicas, si facturas, tus bancos, si tienes trabajadores).',
          'Abajo de la constancia aparece «Tu giro según INEGI»: cada actividad traducida a su clase del SCIAN 2023 (por ejemplo 461110, tiendas de abarrotes). Con ella se compara tu negocio contra los de tu mismo giro. Si una actividad no tiene el nombre exacto, se muestra la clase más parecida; si ves que no es, corrige la actividad.',
        ],
        nota: 'Nada se da por bueno hasta que lo confirmas. Cada dato dice de dónde salió: de tu constancia, de ti o del despacho.',
      },
      {
        titulo: 'El perfil fiscal de cada cliente',
        icono: 'bi-person-lines-fill',
        ruta: '/perfil-fiscal',
        permisos: ['AuxiliarContable.Organizaciones'],
        texto: [
          'En Perfil fiscal elige al cliente: ves su constancia, sus datos y de dónde salió cada uno.',
          'Puedes subir su constancia por él, confirmar datos y corregirlos; lo que captures queda como «Del despacho».',
        ],
      },
    ],
  },
  {
    titulo: 'Leyes',
    temas: [
      {
        titulo: 'Consultar leyes',
        icono: 'bi-journal-text',
        ruta: '/leyes',
        pasos: [
          'Abre «Consultar leyes» en el menú.',
          'Escribe la cita («artículo 27 LISR») o lo que buscas con tus palabras («deducción de automóviles»).',
          'Si sabes de qué ley es, elígela para acotar (LISR, IVA, CFF, Miscelánea, NIF…).',
          'Cada resultado trae la ley, el artículo y su última reforma; el botón del portapapeles copia la cita.',
        ],
        nota: 'Es el texto de la ley tal cual, sin interpretación: lo que hay que hacer en tu caso lo decide tu contador.',
      },
      {
        titulo: 'Leyes por actualizar (despacho)',
        icono: 'bi-journal-arrow-up',
        ruta: '/leyes-por-actualizar',
        permisos: ['AuxiliarContable.Organizaciones'],
        pasos: [
          'Abre «Leyes por actualizar»: están las leyes y reglamentos que subieron los clientes (las de nuestra biblioteca no, esas se actualizan solas).',
          '«Por actualizar»: la ley de ingresos de un año pasado (cada año sale una nueva). «Por revisar»: tiene más de un año; puede estar reformada.',
          'Consigue la versión nueva, pulsa «Subir la versión nueva» (abre «Subir ley municipal» de ese cliente), súbela y quita la vieja.',
        ],
        nota: 'No se bajan solas porque no las encontramos en línea; por eso las subió el cliente.',
      },
      {
        titulo: 'Subir la semana, la quincena o el mes de una vez',
        icono: 'bi-calendar-week',
        ruta: '/mi-informacion/periodo',
        pasos: [
          'Lo mejor es subir cada cosa el día que pasa: se revisa y se corrige al momento. Si no se puede, abre «Mi información › Subir varios días».',
          'Elige si es una semana, una quincena o un mes, y el día con que empieza (en el mes, cualquier día del mes).',
          'Usa las tres casillas: «Facturas» (XML, sus PDF o un .zip con los XML), «Banco» (estados de cuenta en PDF y capturas de transferencias) y «Control interno» (tickets, notas, fotos, contratos). La casilla dice qué es cada archivo, así no hay que buscarlo después.',
          'Caben hasta 100 archivos por casilla en cada subida; si son más, súbelos en tandas. Lo que no trae fecha se acomoda en el mes del periodo; las facturas y los estados de cuenta, en el de su fecha.',
          'El despacho y el auxiliar pueden hacer lo mismo eligiendo al cliente, o en «Conciliación mensual». Por el chat del asistente caben hasta 100 archivos por mensaje.',
        ],
      },
      {
        titulo: 'Vistazo rápido',
        icono: 'bi-clipboard-data',
        ruta: '/concentrado',
        pasos: [
          'Abre «Vistazo rápido» y elige el mes. En «Resumen» ves lo que tienes y lo que debes al cierre del mes, y cuánto cambió contra el mes pasado.',
          'Debajo están «Mis vistazos»: tarjetas con el saldo de lo que te interesa (dinero en caja y bancos, clientes que te deben, proveedores por pagar, impuestos retenidos, ventas y gastos del año…), lo que entró y salió en el mes y cuánto había antes.',
          '«Agregar un vistazo» abre el catálogo, por grupos (lo que tienes, lo que debes, capital, resultados del año) y con buscador. Abre «Una cuenta en específico» para cualquier cuenta o subcuenta del catálogo del SAT (por ejemplo 102.01 o 205). Solo se pueden elegir los del catálogo. Con la «x» quitas uno.',
          'Las pestañas «Lo que debo», «Lo que tengo», «Deudas fiscales», «Ingresos» y «Capital» bajan al detalle de cada cifra hasta la póliza y la factura.',
        ],
        nota: 'Los vistazos que elijas son del cliente: los ve también el despacho.',
      },
      {
        titulo: 'Mis leyes estatales y municipales',
        icono: 'bi-journal-text',
        ruta: '/mis-leyes',
        texto: [
          'Si el sistema no calcula de acuerdo a tu ley estatal o municipal, sube las leyes en este apartado y se trabajará a partir de ahí.',
        ],
        pasos: [
          'Abre «Subir ley municipal» en el menú (o mándasela al asistente por el chat con el clip: él la guarda aquí).',
          'Cuando el motor termina de leerla, queda guardada para el asistente y el PDF se quita de tus documentos. Si otro cliente ya había subido el mismo documento, te dice que ya la teníamos.',
          'Arriba ves «Leyes y reglamentos que te aplican»: por tu domicilio fiscal y lo que haces (giro, trabajadores, local, inmuebles, vehículos, ventas al gobierno) te decimos qué leyes estatales y qué reglamentos de tu municipio te tocan (licencia de funcionamiento, protección civil, anuncios, uso de suelo, construcción, residuos…), por qué y qué te piden. Las que ya tenemos las agregas con «Usar esta ley», sin subirlas.',
          'Si tu municipio aún no está en la plataforma te lo avisamos: de él solo tenemos lo federal y lo estatal. En cada ley o reglamento que nos falte, «Súbela tú» llena el formulario por ti.',
          'Si tu municipio no tiene un reglamento propio de un tema (por ejemplo, de licencias de funcionamiento), te decimos qué otros reglamentos de tu municipio lo tratan y en qué artículos (el Bando, el de mercados, el de comercio en vía pública…).',
          'Si te falta alguna, o es municipal, sube el PDF de la ley (ley de ingresos, de hacienda, código fiscal, reglamento de protección civil, de comercio, de anuncios…), di si es estatal o municipal, el estado y, si es municipal, el municipio.',
          'Se lee artículo por artículo (las páginas escaneadas también) y se busca lo que te toca según tu giro y tu perfil: tasa y día del impuesto sobre nómina, recargos, licencias, protección civil, estímulos…',
          'Cada hallazgo trae la cita textual del artículo. El despacho lo revisa: lo que acepta cambia tus cálculos solo a ti; las obligaciones locales aparecen en «Deudas fiscales».',
          'Abajo puedes preguntar sobre tus leyes; la respuesta sale solo de lo que subiste, con su artículo.',
        ],
        nota: 'Es para llevar el control de todas tus obligaciones de acuerdo con tu negocio; no te apoyamos con trámites presenciales (por ahora, solo en Morelos). Si cambias de giro, contratas trabajadores o abres un local, tus leyes se vuelven a revisar solas. Para que la lista sea exacta, contesta en tu perfil si tienes local, inmuebles o vehículos y si vendes al gobierno.',
      },
      {
        titulo: 'Cobertura municipal (despacho)',
        icono: 'bi-map',
        ruta: '/cobertura-municipal',
        texto: [
          'Mapa de control: qué leyes estatales y qué reglamentos municipales tenemos de cada estado y municipio, medidos contra todo el catálogo (72 leyes estatales y 40 reglamentos municipales).',
          'Cada norma cae en una clase: tenemos; no aplica (A: lo regula el estado, la federación o el municipio; B: no existe ahí o la cubre otra norma); no la encontramos en línea (C: debería existir y no está en ninguna fuente oficial de internet; puede existir sin publicarse); o sin revisar.',
        ],
        pasos: [
          'Abre «Cobertura municipal» en el menú (solo el equipo del despacho).',
          'Arriba, las cifras: estados con todas sus leyes, municipios elegidos con sus reglamentos principales, municipios completos y lo que falta revisar.',
          'En el mapa de México elige qué colorear: «Municipal» (cuánta población vive en un municipio cubierto) o «Estatal» (cuánto del catálogo estatal tenemos). Toca un estado para ver su expediente.',
          'En el expediente: la barra de sus leyes estatales y «Ver ley por ley»; sus municipios con ficha, cada uno con su barra (toca uno para ver reglamento por reglamento, con el motivo de lo que no aplica, qué otros reglamentos lo tratan y la fuente oficial); y los municipios no elegidos, agrupados por el motivo.',
          'Abajo, los clientes en un municipio no cubierto o del que no se supo el municipio: de ellos solo tenemos lo federal y lo estatal.',
          '«Descargar CSV» baja la cobertura para Excel; «Municipios de clientes para el vigía» baja prioridad.txt (solo estado/municipio, sin nombres) para la revisión mensual de reglamentos.',
        ],
        nota: 'Un municipio que ya tiene todo lo que le aplica cuenta como cubierto aunque tenga pocos reglamentos. El cliente de un municipio no cubierto lo ve en su perfil fiscal y en «Mis leyes», y puede subir sus reglamentos.',
      },
      {
        titulo: 'Efectivo y crédito',
        icono: 'bi-cash-coin',
        ruta: '/mi-informacion/dinero/efectivo',
        pasos: [
          'Abre «Efectivo y crédito» y elige el mes: arriba ves cuánto entró y salió en efectivo, lo que falta por pagar y por cobrar.',
          'Agrega una entrada en efectivo (una venta o el corte de caja del día), una salida en efectivo (un gasto), una compra a crédito o una venta a crédito.',
          'Si tienes el ticket, la foto o la factura, súbelo ahí mismo: queda en Documentos y ligado al registro.',
          'Lo comprado o vendido a crédito aparece cada mes hasta que pulses «Ya se pagó» o «Ya se cobró».',
        ],
        nota: 'Lo que no pasa por el banco también es ingreso, gasto o deuda: sin esto el mes queda incompleto. Un mes cerrado ya no se puede cambiar.',
      },
      {
        titulo: 'Pedir factura',
        icono: 'bi-receipt',
        ruta: '/mi-informacion/facturas/pedir',
        pasos: [
          'Abre «Pedir factura» y pulsa «Pedir una factura».',
          'A quién: elige uno de antes o sube su Constancia de Situación Fiscal para llenar RFC, nombre, código postal y régimen exactos.',
          'Uso del CFDI y método de pago (PUE si ya te pagaron, PPD si te pagan después: lleva complemento de pago).',
          'Los conceptos con su clave del SAT, cantidad, unidad, precio e IVA. Recomendación: precio más IVA; si tu precio ya trae el IVA, marca la casilla.',
          '¿No sabes la clave? Toca «Buscar clave» y escribe cómo llamas al producto («reflector LED 50 W»): te propone claves con su unidad; toca una para usarla. Si tus actividades de la constancia no cubren esa venta, te avisa cuál sí.',
          'Al enviar se revisa que cada clave cuadre con su descripción y su unidad (p. ej. un servicio con unidad «Pieza»). Si hay avisos los ves en el concepto: corrígelos o, si estás seguro, «Enviar así».',
          'El despacho la timbra y en la solicitud aparecen el XML y el PDF (también en Documentos); si no se puede, te dice por qué.',
        ],
        nota: 'Por ahora el despacho timbra en su sistema; la emisión automática se conecta cuando se acuerde el plan de facturación.',
      },
      {
        titulo: 'Control interno',
        icono: 'bi-clipboard-check',
        ruta: '/mi-informacion/control/expedientes',
        pasos: [
          'Abre «Control interno» y elige el mes: salen las salidas de dinero del banco (de la conciliación del mes) y las de «Efectivo y crédito».',
          '«Falta probar que ocurrió»: el gasto tiene factura, pero hace falta el contrato, el entregable, una foto o el pedido.',
          '«Falta comprobante o explicación»: no tiene factura; sube el comprobante o escribe qué fue.',
          'Con «Agregar evidencia» sube el archivo (queda en Documentos) o escribe la explicación, o las dos cosas.',
        ],
        nota: 'Ante una revisión del SAT, la factura y el registro contable solos no bastan para probar que la operación existió (materialidad).',
      },
      {
        titulo: 'Contraseñas (e.firma, sellos y CIEC)',
        icono: 'bi-shield-lock',
        ruta: '/credenciales',
        pasos: [
          'Abre «Contraseñas»: ves la e.firma, los sellos digitales para facturar (CSD) y la contraseña del portal del SAT (CIEC), cada certificado con su RFC, su número y su fecha de caducidad; avisa cuando falta poco para que venza.',
          'La primera vez pon tu NIP de 4 dígitos (te pide la contraseña de tu cuenta). Es tuyo: el titular, quien él autorice y el despacho confirman cada quien con el suyo, nunca con el del cliente.',
          '«Ver contraseña» o «Bajar .key» te piden tu NIP (o la contraseña de tu cuenta); la contraseña se oculta sola al minuto.',
          'Para agregar o cambiar la e.firma o un sello: el .cer, el .key y su contraseña. Se comprueba que la contraseña abra la llave y que la llave sea de ese certificado. Puedes tener varios sellos (uno por sucursal o sistema): ponle un nombre a cada uno.',
          '«Quién tiene acceso» (lo ve el titular y el despacho): las personas que el titular invitó; dale o quítale el acceso a cada una. Quien no tiene acceso no puede ni abrir este apartado.',
          'En «Quién las ha usado» queda cada vez que alguien vio, bajó, cambió algo o cambió quién tiene acceso.',
        ],
        nota: 'Solo entran el despacho, el titular del cliente y quien él autorice; darle acceso a alguien es responsabilidad del titular. Cinco intentos fallidos de NIP bloquean 15 minutos.',
      },
      {
        titulo: 'Sentencias',
        icono: 'bi-bank',
        ruta: '/sentencias',
        pasos: [
          'Abre «Sentencias» en el menú.',
          'Describe la situación con tus palabras («proveedor que el SAT dice que no existe», «devolución negada»).',
          'Cada tesis del TFJA o de la SCJN dice a qué conclusión llegó el tribunal, a quién favoreció, qué conviene hacer, qué documentar y qué artículos interpreta.',
          'Una jurisprudencia es obligatoria; una tesis aislada o un precedente orientan. El portapapeles copia la cita.',
          'El equipo del despacho tiene el botón «Actualizar»: baja lo nuevo de los sitios oficiales y lo estudia; puede tardar.',
        ],
        nota: 'La conclusión y el «qué hacer» los resume Claude del texto publicado: para un escrito, cita la tesis y lee su texto completo.',
      },
    ],
  },
  {
    titulo: 'Actividad',
    temas: [
      {
        titulo: 'Ver quién hizo qué',
        icono: 'bi-clock-history',
        ruta: '/actividad',
        permisos: ['AuxiliarContable.Actividad'],
        texto: [
          'En Actividad está, día por día, lo que hizo cada quien: quién entró, a quién invitó y qué cambió en las organizaciones. Filtra por persona, por organización o por tipo.',
          'Lo repetido seguido (editar lo mismo varias veces) sale una vez con «×».',
          'Las acciones se guardan 30 días; las invitaciones aceptadas quedan siempre.',
        ],
      },
    ],
  },
  {
    titulo: 'Organizaciones',
    temas: [
      {
        titulo: 'Gestionar a la gente de tu organización',
        icono: 'bi-building',
        ruta: '/mi-organizacion',
        salvoPermisos: ['AuxiliarContable.Organizaciones'],
        texto: [
          'En Mi cuenta → Mi organización ves tu organización y tu papel en ella.',
          'Si eres su Administrador, ahí invitas a personas de tu empresa, cambias su papel o las quitas. Cada papel: Administrador (además gestiona a la gente), Miembro (sube y ve) y Solo ve.',
        ],
        nota: 'Una organización no puede quedarse sin administrador: nombra a otro antes de dejar de serlo.',
      },
      {
        titulo: 'Dar acceso a un cliente',
        icono: 'bi-building',
        ruta: '/organizaciones',
        permisos: ['AuxiliarContable.Organizaciones'],
        pasos: [
          'Ve a Organizaciones y crea una con el nombre del cliente (una persona física, una empresa o un grupo de empresas).',
          'Invita a la persona del cliente con el rol Usuario y elige su organización y su papel en ella en la misma invitación (o créala ahí con «Nueva»). Al aceptar, entra ya dentro.',
          'Nombra a una persona del cliente Administrador de su organización (en la lista de Personas): desde «Mi organización» invitará y gestionará a su propia gente, sin depender de ti.',
        ],
        nota: 'Una cuenta de cliente siempre se crea dentro de una organización: Invitaciones y Usuarios no dejan continuar sin elegirla. Quitar a alguien de la organización le corta el acceso al momento. El equipo del despacho (Owner y Administradores) ve todo lo de las organizaciones sin pertenecer a ninguna.',
      },
    ],
  },
  {
    titulo: 'Personas',
    temas: [
      {
        titulo: 'Invitar a alguien',
        icono: 'bi-envelope-plus',
        ruta: '/invitaciones',
        permisos: ['AbpIdentity.Users.Create'],
        pasos: [
          'Ve a Administración → Invitaciones (o «Invitar» en Usuarios).',
          'Elige el rol —solo aparecen los que están por debajo del tuyo— y escribe su correo.',
          'Pulsa «Enviar invitación». Le llega un enlace para crear su cuenta.',
          'Sigue el estado en la lista: Pendiente, Aceptada, Vencida o Revocada. «Reenviar» manda un enlace nuevo.',
        ],
        nota: 'Invitar es mejor que crear la cuenta a mano: no tienes que inventar contraseñas y el correo queda verificado.',
      },
      {
        titulo: 'Crear una cuenta sin correo',
        icono: 'bi-person-plus',
        ruta: '/identity/users',
        permisos: ['AbpIdentity.Users.Create'],
        pasos: [
          'En Usuarios pulsa «Crear a mano» y marca «Aún no tiene correo».',
          'Pon su usuario, su rol y una contraseña temporal, y pásasela en persona.',
          'Al entrar, la consola le pedirá registrar y verificar su correo y su teléfono.',
        ],
      },
      {
        titulo: 'Gestionar usuarios',
        icono: 'bi-person-lines-fill',
        ruta: '/identity/users',
        permisos: ['AbpIdentity.Users.Update'],
        texto: [
          'En Usuarios editas los datos de cada persona, su rol y su contraseña. Solo ves y tocas a quien está por debajo de ti.',
          'Para pausar el acceso de alguien sin perder su historial, desmarca «Activo» en vez de eliminarlo.',
        ],
      },
      {
        titulo: 'Si alguien no puede entrar',
        icono: 'bi-shield-x',
        ruta: '/identity/users',
        permisos: ['AbpIdentity.Users.Update'],
        pasos: [
          'Si olvidó la contraseña: en Usuarios, «Editar» y escríbele una nueva.',
          'Si tiene la verificación en dos pasos y no le llega el código ni tiene códigos de recuperación: al editarla, en «Seguridad», pulsa «Quitar verificación en dos pasos».',
        ],
        nota: 'Hazlo solo si confirmaste que es esa persona quien lo pide: es justo lo que intentaría quien quiere robarle la cuenta. Queda registrado.',
      },
      {
        titulo: 'Permisos de una persona',
        icono: 'bi-key',
        ruta: '/identity/users',
        permisos: ['AbpIdentity.Users.ManagePermissions'],
        texto: ['El botón de la llave en Usuarios da permisos a una sola persona, además de los de su rol. Úsalo para excepciones.'],
      },
    ],
  },
  {
    titulo: 'Roles y marca',
    temas: [
      {
        titulo: 'Roles y permisos',
        icono: 'bi-shield-lock',
        ruta: '/identity/roles',
        permisos: ['AbpIdentity.Roles.Create', 'AbpIdentity.Roles.ManagePermissions'],
        pasos: [
          'En Administración → Roles ves los roles que puedes gestionar.',
          'Para un puesto nuevo (por ejemplo «Analista» o «Supervisor»), crea un rol y elige su NIVEL: Usuario no gestiona a nadie; Administrador gestiona a los Usuarios; Owner, a Administradores y Usuarios.',
          'En «Opciones → Permisos» marca qué puede hacer.',
          'Asígnalo al invitar o al editar a una persona.',
        ],
        nota: 'Solo puedes crear roles de un nivel por debajo del tuyo y dar permisos que tú tienes. El nivel de los roles propios (Owner, Administrador, Usuario) no se cambia.',
      },
      {
        titulo: 'La marca',
        icono: 'bi-palette',
        ruta: '/branding',
        permisos: ['AuxiliarContable.Branding'],
        texto: ['En Sistema → Marca subes el logo y eliges el color principal. Se aplica a la consola y a la pantalla de entrar.'],
      },
    ],
  },
  {
    titulo: 'Operación',
    temas: [
      {
        titulo: 'Invisible para los demás',
        icono: 'bi-eye-slash',
        nivelMinimo: 3,
        texto: [
          'Tu cuenta no aparece en ninguna lista, ni tus auditorías, invitaciones o roles. Si alguien la pide por la API recibe «no existe».',
          'Las invitaciones que mandas no llevan tu nombre.',
        ],
      },
      {
        titulo: 'Estado, métricas y trabajos',
        icono: 'bi-hdd-stack',
        ruta: '/system-status',
        permisos: ['AuxiliarContable.SystemStatus', 'AuxiliarContable.Jobs', 'AuxiliarContable.Metrics'],
        texto: [
          'Sistema reúne Estado, Métricas, Auditoría, Alertas, Seguridad (IPs bloqueadas) y Trabajos en segundo plano.',
          'Si un correo no llega, mira Trabajos: el envío se reintenta solo y ahí queda el último error de Brevo.',
        ],
      },
    ],
  },
];

/** Qué puede hacer cada rol, tal como nacen (ver PermisosInicialesPorRol en el backend). */
export const MATRIZ: { accion: string; usuario: boolean; administrador: boolean; owner: boolean }[] = [
  { accion: 'Ver la información de su organización (según su papel en ella)', usuario: true, administrador: true, owner: true },
  { accion: 'Gestionar a la gente de su organización (si es su Administrador)', usuario: true, administrador: true, owner: true },
  { accion: 'Ver y gestionar a todos los clientes (organizaciones) y sus personas', usuario: false, administrador: true, owner: true },
  { accion: 'Ver la actividad (quién hizo qué)', usuario: false, administrador: true, owner: true },
  { accion: 'Invitar y gestionar Usuarios', usuario: false, administrador: true, owner: true },
  { accion: 'Invitar y gestionar Administradores', usuario: false, administrador: false, owner: true },
  { accion: 'Crear roles y decidir sus permisos', usuario: false, administrador: false, owner: true },
  { accion: 'Cambiar la marca (logo y color)', usuario: false, administrador: false, owner: true },
];

/** El nivel de quien tiene estos roles: el de su rol más alto. */
export function nivelDeRoles(roles: string[] | undefined | null): number {
  const niveles = (roles ?? []).map(r => {
    switch (r.toLowerCase()) {
      case 'admin':
        return 3;
      case 'owner':
        return 2;
      case 'administrador':
        return 1;
      default:
        return 0;
    }
  });
  return Math.max(0, ...niveles);
}

/** Las secciones con solo los temas que esta persona puede usar; las vacías desaparecen. */
export function manualPara(tienePermiso: (p: string) => boolean, nivel: number, chat = true): Seccion[] {
  return SECCIONES.map(s => ({
    ...s,
    temas: s.temas.filter(
      t =>
        (!t.permisos || t.permisos.some(tienePermiso)) &&
        !(t.salvoPermisos ?? []).some(tienePermiso) &&
        (t.nivelMinimo === undefined || nivel >= t.nivelMinimo) &&
        (chat || !t.chat),
    ),
  })).filter(s => s.temas.length > 0);
}
