using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Unicode;
using System.Threading.Tasks;
using AuxiliarContable.Autorizacion;
using AuxiliarContable.Bancos;
using AuxiliarContable.Boveda;
using AuxiliarContable.Cartera;
using AuxiliarContable.Documentos;
using AuxiliarContable.Facturacion;
using AuxiliarContable.IA;
using AuxiliarContable.Identity;
using AuxiliarContable.Invitaciones;
using AuxiliarContable.MotorFiscal;
using AuxiliarContable.Organizaciones;
using AuxiliarContable.PerfilesFiscales;
using Volo.Abp;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Linq;
using Volo.Abp.Domain.Entities;

namespace AuxiliarContable.Conversaciones;

/// <summary>
/// Lo que el asistente puede HACER. Cada herramienta llama al mismo servicio que usaría la
/// pantalla, con los permisos de quien escribe: el modelo no tiene más poder que la persona.
/// El cliente activo lo pone el código, nunca el modelo (no hay «organizacionId» en ningún esquema).
///
/// <para>Las de la plataforma (perfil, documentos, clientes y personas) y las del motor fiscal
/// (<c>motores-fiscales</c>, ver <see cref="IMotorFiscal"/>): leer CFDI y estados de cuenta, conciliar
/// y todo cálculo fiscal es del motor; la consola solo le pregunta.</para>
///
/// <para>Las validaciones son las de siempre (<see cref="PerfilFiscalAppService.Normalizar"/>):
/// si el modelo manda algo mal, recibe el error como resultado y se lo pregunta a la persona.</para>
/// </summary>
public class HerramientasDelAsistente : ITransientDependency
{
    public const string ConsultarPerfil = "consultar_perfil";
    public const string GuardarDato = "guardar_dato_del_perfil";
    public const string ConfirmarDato = "confirmar_dato_del_perfil";
    public const string BuscarDocumentos = "buscar_documentos";
    public const string ResumenDeDocumentos = "resumen_de_documentos";
    public const string ResumenDeCartera = "resumen_de_cartera";
    public const string CrearCliente = "crear_cliente";
    public const string InvitarPersona = "invitar_persona";
    public const string PersonasDelCliente = "personas_del_cliente";
    public const string CambiarPapel = "cambiar_papel";
    public const string QuitarPersona = "quitar_persona";
    public const string ConsultarLeyes = "consultar_leyes";
    public const string ConsultarSentencias = "consultar_sentencias";
    public const string ConciliarMes = "conciliar_mes";
    public const string BuscarOperaciones = "buscar_operaciones";
    public const string ExplicarOperacion = "explicar_operacion";
    public const string PolizasDelMes = "polizas_del_mes";
    public const string ImpuestosDelMes = "impuestos_del_mes";
    public const string ProveedoresDelCliente = "proveedores_del_cliente";
    public const string ClientesDelNegocio = "clientes_del_negocio";
    public const string BancosDelNegocio = "bancos_del_negocio";
    public const string InventariosDelNegocio = "inventarios_del_negocio";
    public const string RiesgosDelNegocio = "riesgos_del_negocio";
    public const string PermisosDelNegocio = "permisos_del_negocio";
    public const string GuardarPermiso = "guardar_permiso";
    public const string MarcarGobierno = "marcar_cliente_gobierno";
    public const string RentasDelNegocio = "rentas_del_negocio";
    public const string ResultadosDelNegocio = "estado_de_resultados";
    public const string FlujosDelNegocio = "flujos_de_efectivo";
    public const string CapitalDelNegocio = "cambios_en_el_capital";
    public const string NotasDelNegocio = "notas_a_los_estados";
    public const string DeclararRentas = "declarar_rentas";
    public const string CompletarNota = "completar_nota";
    public const string AnotarDelNegocio = "anotar_del_negocio";
    public const string ActividadesDelNegocio = "estado_de_actividades";
    public const string DeclararRestricciones = "declarar_restricciones";
    public const string LeyesQueLeAplican = "leyes_que_le_aplican";
    public const string EncuadrarPregunta = "encuadrar_pregunta";
    public const string BuscarClaveSat = "buscar_clave_sat";
    public const string RevisarClaves = "revisar_claves";
    public const string AnalizarOperacion = "analizar_operacion";
    public const string Solicitar = "solicitar";
    public const string TarifaIsr = "tarifa_isr";
    public const string ActividadEnElSat = "actividad_en_el_sat";
    public const string ComercioExterior = "comercio_exterior";
    public const string RelacionesEntreLeyes = "relaciones_entre_leyes";
    public const string LeerLey = "leer_ley";
    public const string VerSolicitudes = "ver_solicitudes";
    public const string ResolverSolicitud = "resolver_solicitud";
    public const string SolicitudesPendientes = "solicitudes_pendientes";
    public const string GenerarArchivo = "generar_archivo";
    public const string DescargaDelSat = "descarga_del_sat";
    public const string AmarrarOperaciones = "amarrar_operaciones";
    public const string ImpuestosEstatales = "impuestos_estatales";
    public const string ProyectarNomina = "proyectar_nomina";
    public const string CalcularRecargos = "calcular_recargos";
    public const string BuscarEnMisLeyes = "buscar_en_mis_leyes";
    public const string PasarAMisLeyes = "pasar_a_mis_leyes";

    /// <summary>De la conciliación, el modelo recibe un resumen y hasta este número de pendientes por lista.</summary>
    private const int MaxPendientesPorLista = 15;

    /// <summary>Lo que se le pasa al modelo de cada artículo: los largos se recortan (cuestan tokens en cada turno).</summary>
    private const int MaxCaracteresPorArticulo = 3000;

    /// <summary>Consultar leyes no toca datos de nadie: vale igual en la conversación de un cliente y en la de la cartera.</summary>
    private static readonly HerramientaDelModelo DeBuscarClave = new(BuscarClaveSat,
                "La clave SAT (c_ClaveProdServ) y la unidad para FACTURAR o registrar un producto o servicio: «¿qué clave uso " +
                "para reflectores LED?», «clave para servicio de instalación eléctrica». Pásale cómo se llama la cosa (puede traer " +
                "marca, color y medidas: las quita). Devuelve claves candidatas con su descripción oficial, la unidad sugerida y " +
                "si las actividades de SU constancia describen esa venta según el Anexo 6 RMF (y cuál sí, si no). Explica por qué " +
                "la primera es la mejor por lo que ES el objeto; si dos son defendibles, dilo. La clave la decide el objeto, no la " +
                "actividad. Avísale si su constancia no cubre la venta.",
                """{"type":"object","properties":{"descripcion":{"type":"string","minLength":2,"maxLength":300}},"required":["descripcion"]}""");

    /// <summary>Armar un archivo no toca datos de nadie: vale en las dos conversaciones y para cualquiera que escribe.</summary>
    private static readonly HerramientaDelModelo DeGenerarArchivo = new(GenerarArchivo,
                "Arma un archivo para descargar cuando la persona lo pida, y SIEMPRE que tu respuesta sea un cálculo: Excel, PDF, Word, PowerPoint o CSV («pásamelo en " +
                "Excel», «hazme un PDF», «una presentación con esto»). En «contenido» va TODO lo que debe llevar, ya con los datos " +
                "que consultaste, en markdown: títulos «# …» y «## …» (en PowerPoint cada «##» es una diapositiva), párrafos, " +
                "listas y tablas «| a | b |». Importes como «$1,234.50» y porcentajes como «16%»: en Excel quedan como números, y " +
                "un último renglón «Total» que cuadra queda como SUMA. " +
                "EXCEL DE UN CÁLCULO (finiquito, liquidación, retención de ISR, aguinaldo, PTU, pago provisional, conciliación, " +
                "cualquier cuenta que hiciste): manda además «calculo» para que el Excel lleve el desglose CON FÓRMULAS, no solo " +
                "cantidades. La primera hoja es el resumen (cada resultado ligado a su renglón), luego tus hojas de cálculo y, si " +
                "las usas, una hoja de tablas (tarifa del art. 96, tabla de vacaciones, UMA, factores). Cada renglón es un DATO " +
                "(«valor», queda en amarillo para que lo cambien) o una CUENTA («formula» con los ids de otros renglones o tablas, " +
                "p. ej. «sd * dias_aguinaldo / 365 * dias_trabajados», «BUSCARV(base, tarifa, 1, VERDADERO)», «SI(x>0; x; 0)»); " +
                "sin valor ni fórmula es subtítulo. Nunca escribas celdas (B5): solo ids. En «nota» va de dónde sale (artículo). " +
                "Desglosa paso a paso como lo explicaste en la conversación, y que los resultados coincidan con los que diste. " +
                "UNA HOJA POR CÁLCULO: una de «Datos» (ingresos, tasas, salario, UMA: los supuestos en amarillo) y una hoja para " +
                "cada contribución (IVA, ISR, Nómina, IMSS, INFONAVIT, ISN…), con su base, su tasa y su resultado ligados por " +
                "ids (p. ej. «Total de ingresos» → «Tasa 7 %» → «IVA a pagar = ingresos * tasa_iva»); el resumen solo trae los " +
                "resultados de cada hoja y su % de los ingresos («iva / ingresos», formato porcentaje). " +
                "MES POR MES: si la piden, la hoja lleva «columnas» (Enero…Diciembre) y cada renglón «valores» (uno por mes) o una " +
                "«formula» que se aplica a cada mes; un id de otra hoja con las mismas columnas es el MISMO mes, y cada renglón lleva " +
                "su columna Total (que es lo que va al resumen). " +
                "GRÁFICA al pie del resumen con «grafica»: «pastel» para cómo se reparte un total (a dónde se van los ingresos; " +
                "sin el total ni los porcentajes), «columnas» o «barras» para comparar importes, «lineas» o «columnas» con «hoja» y " +
                "«renglones» para ver los meses. " +
                "NÓMINA: si la calculaste con proyectar_nomina, NO copies sus cifras a mano: manda «calculo.nomina» con «entrada» " +
                "(lo mismo que le diste a proyectar_nomina) y el sistema agrega el papel de trabajo CON FÓRMULAS: Datos de la nómina " +
                "(salario, trabajadores, prima de riesgo, UMA, tasas: en amarillo), Percepciones (con lo gravado y exento de ISR, y " +
                "renglones para escribir horas extra, bonos o premios de cualquier mes), ISR retenido, IMSS e INFONAVIT (con el SBC), " +
                "ISN y Costo de la nómina; si cambian un dato, todo se recalcula. Los meses van plegados (se ve el anual) salvo " +
                "«mes_por_mes»: true, que solo pones si pidieron el detalle por mes. En tu resumen y tus hojas (IVA, ISR del negocio) " +
                "liga sus totales por id: nom_percepciones, nom_imss_patron, nom_retiro, nom_cesantia, nom_infonavit, nom_isn_mes, " +
                "nom_costo, nom_isr (y nom_ingresos si diste ingresos_anuales); tus ids no empiezan con «nom». Sin resumen tuyo, va " +
                "el de la nómina con su gráfica. " +
                "Si una fórmula falla, te digo cuál; corrígela y vuelve a llamar. " +
                "PDF O WORD FORMAL: «contenido» es el resumen tal cual de la conversación; en «formal» va, en hoja aparte, el " +
                "documento formal listo para usarse (el finiquito o recibo para que la persona lo firme, una carta, un acuse): " +
                "redacción formal, lugar y fecha, nombres, importes con letra si aplica, y cada firma como «[[firma: Nombre | Puesto]]». " +
                "Deja «________» donde falte un dato que no tienes; no lo inventes. " +
                "Al terminar, dile que el botón para descargarlo quedó debajo de tu respuesta; no pongas enlaces.",
                """
                {"type":"object","properties":{
                  "formato":{"type":"string","enum":["excel","pdf","word","powerpoint","csv"]},
                  "nombre":{"type":"string","maxLength":80,"description":"Nombre del archivo sin extensión: de qué es, con los datos clave de la pregunta (concepto, periodo, cifra), p. ej. «Retención ISR semanal sueldo 320.21 noviembre 2026», «Gastos de octubre 2026» (ejemplos de forma: usa los datos de esta conversación). Nunca genérico («Cálculo», «Respuesta», «Archivo»). También es el título del resumen."},
                  "contenido":{"type":"string","minLength":2,"maxLength":60000},
                  "formal":{"type":"string","maxLength":30000,"description":"Solo PDF o Word: el documento formal en markdown que va después del resumen, en hoja aparte."},
                  "calculo":{"type":"object","description":"Solo Excel: el desglose con fórmulas.","properties":{
                    "resumen":{"type":"array","maxItems":40,"items":{"type":"object","properties":{
                      "concepto":{"type":"string"},
                      "ref":{"type":"string","description":"El id del renglón de donde sale, o una cuenta con ids."},
                      "formato":{"type":"string","enum":["moneda","porcentaje","numero","entero","dias","factor","texto","fecha"]}},
                     "required":["concepto","ref"]}},
                    "hojas":{"type":"array","maxItems":10,"items":{"type":"object","properties":{
                      "nombre":{"type":"string","maxLength":31},
                      "columnas":{"type":"array","minItems":2,"maxItems":13,"items":{"type":"string"},"description":"Solo para una hoja por meses: Enero…Diciembre."},
                      "renglones":{"type":"array","maxItems":200,"items":{"type":"object","properties":{
                        "id":{"type":"string","description":"Letras, números y _; empieza con letra. Solo si otra fórmula lo usa o va al resumen."},
                        "concepto":{"type":"string"},
                        "valor":{"type":["number","string"],"description":"Dato de entrada (número, o texto como un nombre o una fecha)."},
                        "valores":{"type":"array","items":{"type":["number","string"]},"description":"En una hoja con columnas: un dato por columna."},
                        "formula":{"type":"string","description":"Cuenta con ids, en español o inglés (SUMA, SI, BUSCARV, REDONDEAR, MAX, MIN). Punto decimal."},
                        "formato":{"type":"string","enum":["moneda","porcentaje","numero","entero","dias","factor","texto","fecha"]},
                        "nota":{"type":"string","description":"Cómo se calcula y su fundamento."}},
                       "required":["concepto"]}}},
                     "required":["nombre","renglones"]}},
                    "tablas":{"type":"array","maxItems":8,"items":{"type":"object","properties":{
                      "id":{"type":"string"},
                      "titulo":{"type":"string"},
                      "encabezados":{"type":"array","items":{"type":"string"}},
                      "filas":{"type":"array","maxItems":400,"items":{"type":"array","items":{"type":["number","string"]}}},
                      "nota":{"type":"string","description":"Fuente, p. ej. «Anexo 8 RMF 2026, tarifa mensual»."}},
                     "required":["id","filas"]}},
                    "grafica":{"type":"object","properties":{
                      "tipo":{"type":"string","enum":["pastel","columnas","barras","lineas"]},
                      "titulo":{"type":"string","maxLength":80},
                      "conceptos":{"type":"array","items":{"type":"string"},"description":"Conceptos del resumen que van en la gráfica (tal cual); sin ella, los importes que no son total."},
                      "hoja":{"type":"string","description":"Solo para graficar los meses de una hoja con columnas."},
                      "renglones":{"type":"array","items":{"type":"string"},"description":"Con «hoja»: los ids de los renglones que van como series."}},
                     "required":["tipo"]},
                    "nomina":{"type":"object","description":"El papel de trabajo de la nómina con fórmulas, armado por el sistema.","properties":{
                      "entrada":{"type":"object","description":"Lo mismo que le diste a proyectar_nomina (anio, estado, zona, prima_riesgo, ingresos_anuales, grupos…)."},
                      "mes_por_mes":{"type":"boolean","description":"true solo si pidieron ver mes por mes: los meses quedan abiertos y la gráfica es por mes."}},
                     "required":["entrada"]}},
                   "description":"Lleva «hojas» y «resumen», o «nomina» (con o sin hojas propias)."}},
                 "required":["formato","contenido"]}
                """);

    /// <summary>Lo estatal de un estado: solo el nombre del estado va al motor; vale en las dos conversaciones.</summary>
    private static readonly HerramientaDelModelo DeImpuestosEstatales = new(ImpuestosEstatales,
                "Lo ESTATAL de cualquiera de los 32 estados para un ejercicio: el impuesto sobre nóminas (tasa vigente, artículo, " +
                "publicación oficial y liga, cotejado con la ley del estado), el día de pago y la tasa de recargos, otros impuestos " +
                "estatales que tenemos (hospedaje) y las leyes del estado que están en el catálogo con su liga oficial. ÚSALA SIEMPRE " +
                "que se hable de ISN, impuesto sobre nóminas o impuestos del estado, antes de decir que no lo encontraste. El estado " +
                "sale del domicilio fiscal del perfil o de lo que diga la persona. Lo municipal (predial, licencia de funcionamiento, " +
                "anuncios, protección civil) está en leyes_que_le_aplican, con el domicilio del cliente.",
                """{"type":"object","properties":{"estado":{"type":"string","minLength":2,"maxLength":60},"anio":{"type":"integer","minimum":2000,"maximum":2100}},"required":["estado"]}""");

    /// <summary>La calculadora de nómina del motor para una plantilla hipotética o descrita en el chat: vale en las dos conversaciones.</summary>
    private static readonly HerramientaDelModelo DeProyectarNomina = new(ProyectarNomina,
                "Calcula el COSTO de una plantilla de trabajadores en un año con la calculadora de nómina del sistema (sin IA): " +
                "sueldos, aguinaldo, vacaciones y prima vacacional (las de LEY van SIEMPRE, aunque no las mencionen), salario base " +
                "de cotización con su factor de integración, ISR retenido, cuotas del IMSS por ramo (enfermedad y maternidad, " +
                "invalidez y vida, riesgo de trabajo, guarderías), retiro, cesantía y vejez (tabla del año), INFONAVIT e impuesto " +
                "sobre nóminas del estado, mes por mes y en el año, con el porcentaje sobre los ingresos si los das. ÚSALA SIEMPRE " +
                "que pregunten cuánto cuesta tener trabajadores, cuánto se paga de IMSS, INFONAVIT o ISN, o una proyección de " +
                "contribuciones con nómina: no calcules cuotas a mano. Otras percepciones (puntualidad, asistencia, despensa, bono, " +
                "comisiones, horas extra) SOLO si la persona las dijo; la herramienta dice cómo grava cada una (ISR, SBC, ISN). " +
                "Si no dicen el giro ni la prima de riesgo, no la pases: usa la mínima de ley y lo explica. Si no dicen el salario, " +
                "pregunta; «el mínimo» es minimo=true. por_mes=true solo si piden la proyección mes por mes. Con VARIOS trabajadores o " +
                "puestos manda detalle_meses con los meses que pidieron (p. ej. [1,2]; si no dicen, [1]): cada grupo trae " +
                "«por_trabajador» con el sueldo de una quincena, sueldo, otras percepciones, total, ISR, IMSS obrero, neto, cuotas " +
                "del patrón, ISN y costo de UN trabajador en esos meses: con eso armas el desglose por trabajador sin calcular a mano.",
                """
                {"type":"object","properties":{
                  "anio":{"type":"integer","minimum":2023,"maximum":2030},
                  "estado":{"type":"string","maxLength":60,"description":"Estado del centro de trabajo (impuesto sobre nóminas)."},
                  "zona":{"type":"string","enum":["general","frontera"]},
                  "prima_riesgo":{"type":"number","exclusiveMinimum":0,"maximum":15,"description":"% de la empresa, si lo dieron."},
                  "clase_riesgo":{"type":"string","enum":["I","II","III","IV","V"],"description":"Solo si se sabe la clase por el giro."},
                  "salario_minimo":{"type":"number","exclusiveMinimum":0,"description":"Solo si dieron el del año y el sistema no lo tiene."},
                  "uma_diaria":{"type":"number","exclusiveMinimum":0},
                  "ingresos_anuales":{"type":"number","minimum":0,"description":"Para el porcentaje sobre ingresos."},
                  "por_mes":{"type":"boolean"},
                  "detalle_meses":{"type":"array","maxItems":12,"items":{"type":"integer","minimum":1,"maximum":12}},
                  "grupos":{"type":"array","minItems":1,"maxItems":20,"items":{"type":"object","properties":{
                    "puesto":{"type":"string","maxLength":60},
                    "cuantos":{"type":"integer","minimum":1,"maximum":5000},
                    "salario_diario":{"type":"number","exclusiveMinimum":0},
                    "minimo":{"type":"boolean","description":"Gana el salario mínimo del año."},
                    "antiguedad_anios":{"type":"number","minimum":0,"maximum":60},
                    "dias_aguinaldo":{"type":"integer","minimum":15,"maximum":365},
                    "prima_vacacional_pct":{"type":"number","minimum":25,"maximum":200},
                    "mes_vacaciones":{"type":"integer","minimum":1,"maximum":12},
                    "otras":{"type":"array","maxItems":10,"items":{"type":"object","properties":{
                      "tipo":{"type":"string","enum":["puntualidad","asistencia","despensa","bono","comisiones","horas_extra","otra"]},
                      "concepto":{"type":"string","maxLength":60},
                      "importe_mensual":{"type":"number","minimum":0},
                      "importe_anual":{"type":"number","minimum":0},
                      "mes":{"type":"integer","minimum":1,"maximum":12},
                      "horas_dobles_mes":{"type":"number","minimum":0,"maximum":60},
                      "horas_triples_mes":{"type":"number","minimum":0,"maximum":20}},
                      "required":["tipo"]}}},
                    "required":["cuantos"]}}},
                 "required":["anio","grupos"]}
                """);

    private static readonly HerramientaDelModelo DeCalcularRecargos = new(CalcularRecargos,
                "Actualización (art. 17-A CFF) y recargos (art. 21 CFF) de impuestos que no se pagaron a tiempo, al día en que se " +
                "pagarían, con la calculadora del sistema (INPC y tasa de recargos oficiales). Úsala para «¿cuánto pago si me " +
                "atrasé?», «¿cuánto debo de mi IVA de marzo?». Por adeudo: concepto, importe histórico y fecha_limite (el día en " +
                "que vencía, p. ej. el 17 del mes siguiente). fecha_pago vacía = hoy. No calcules recargos a mano.",
                """
                {"type":"object","properties":{
                  "adeudos":{"type":"array","minItems":1,"maxItems":50,"items":{"type":"object","properties":{
                    "concepto":{"type":"string","maxLength":80},
                    "importe":{"type":"number","exclusiveMinimum":0},
                    "fecha_limite":{"type":"string","format":"date"}},
                    "required":["importe","fecha_limite"]}},
                  "fecha_pago":{"type":"string","format":"date"}},
                 "required":["adeudos"]}
                """);

    private static readonly HerramientaDelModelo DeRevisarClaves = new(RevisarClaves,
                "¿Está bien la clave SAT de una factura? Con uuid revisa todos los conceptos de esa factura de su bóveda " +
                "(emitida o recibida); sin uuid, los conceptos que te dé (clave, unidad, descripción). Señala inconsistencias: " +
                "clave o unidad inexistentes, servicio con unidad de bien (o al revés), descripción que no corresponde a la clave " +
                "o tan genérica que no dice qué se compró, y propone claves por el objeto. En una RECIBIDA, una clave que no " +
                "corresponde a lo que realmente se compró hay que aclararla con el proveedor (puede pedir que la cancele y la " +
                "reexpida); no la corrige el cliente. Usa buscar_operaciones para encontrar el uuid si no lo tiene.",
                """
                {"type":"object","properties":{
                  "uuid":{"type":"string","minLength":36,"maxLength":36},
                  "conceptos":{"type":"array","maxItems":60,"items":{"type":"object","properties":{
                    "clave":{"type":"string","maxLength":12},"unidad":{"type":"string","maxLength":6},
                    "descripcion":{"type":"string","maxLength":1000}}}}}}
                """);

    private static readonly HerramientaDelModelo DeLeyes = new(ConsultarLeyes,
        "Busca en las leyes federales vigentes (LISR, LIVA, CFF, LIEPS, LFT, LSS, Ley del INFONAVIT…), sus reglamentos, la " +
        "Resolución Miscelánea Fiscal 2026 con TODOS sus anexos, las RGCE y las NIF. Devuelve los fragmentos más relevantes con " +
        "ley, artículo y última reforma. Úsala SIEMPRE que la respuesta dependa de la ley y cita ley y artículo. Busca con las " +
        "palabras de la ley o la cita («artículo 27 LISR»). «ley» acota a unas siglas. Dónde está cada cosa: RMF (reglas); " +
        "RMF-A8 tarifas de ISR (retenciones a salarios «calculada en días» —la semanal es la diaria por 7—, mensual, anual, " +
        "RESICO); RMF-A2 fichas de trámite; RMF-A3C y RMF-A7C criterios; RMF-A24 contabilidad electrónica; RMF-A29C CFDI; " +
        "RMF-A5 cantidades actualizadas; Reg_LISR_060516 reglamento de la LISR (Reg_LIVA_250914, Reg_CFF los demás); LAdua Ley " +
        "Aduanera, LCE comercio exterior, RGCE reglas de comercio exterior. «fracción arancelaria de <mercancía>» trae las " +
        "fracciones de la tarifa (LIGIE) que coinciden, con su impuesto de importación y de exportación. Si la primera búsqueda no trae lo que necesitas, NO te rindas: " +
        "reformula con otras palabras, acota con «ley» y lee el documento seguido con leer_ley.",
        """{"type":"object","properties":{"pregunta":{"type":"string","minLength":2,"maxLength":300},"ley":{"type":"string","maxLength":20}},"required":["pregunta"]}""");

    /// <summary>Leer una ley seguida tampoco es de nadie.</summary>
    private static readonly HerramientaDelModelo DeLeerLey = new(LeerLey,
        "Lee un ordenamiento SEGUIDO, por partes (3 fragmentos por vez): las tablas completas de un anexo, un capítulo, lo que " +
        "sigue de un artículo. «clave» son las siglas que devuelve consultar_leyes (LISR, RMF, RMF-A8, Reg_LISR_060516…); " +
        "«articulo» empieza en ese artículo con TODAS sus partes (los largos vienen en «parte 1 de 3»: léelo completo antes de " +
        "concluir, las últimas fracciones traen topes, excepciones y multas); «desde» el fragmento por el que empiezas (usa " +
        "«siguiente» para continuar). Úsala cuando consultar_leyes te dé un trozo y necesites el artículo o la tabla completa.",
        """{"type":"object","properties":{"clave":{"type":"string","minLength":2,"maxLength":40},"articulo":{"type":"string","maxLength":30},"desde":{"type":"integer","minimum":0}},"required":["clave"]}""");

    /// <summary>La tarifa de ISR tampoco es de nadie: vale en el chat de un cliente y en el de la cartera.</summary>
    private static readonly HerramientaDelModelo DeTarifa = new(TarifaIsr,
            "Tarifa de ISR para retener a salarios (art. 96 LISR y Anexo 8 de la RMF 2026) de un periodo de pago: diario, " +
            "semanal, decenal, catorcenal, quincenal o mensual, con sus renglones (límite inferior y superior, cuota fija, " +
            "% sobre el excedente). Con «base» (lo GRAVADO del periodo, sin lo exento) devuelve además el cálculo paso a paso: " +
            "excedente, impuesto marginal, ISR de la tarifa, subsidio para el empleo 2026 e ISR a retener. Úsala SIEMPRE para " +
            "tarifas o retenciones de sueldos: no las calcules de memoria. «mes» (1-12) cambia el subsidio de enero.",
            """{"type":"object","properties":{"periodo":{"type":"string","enum":["diario","semanal","decenal","catorcenal","quincenal","mensual"]},"base":{"type":"number","minimum":0},"mes":{"type":"integer","minimum":1,"maximum":12}},"required":["periodo"]}""");

    /// <summary>Las cifras del país tampoco son de nadie: vale en el chat de un cliente y en el de la cartera.</summary>
    private static readonly HerramientaDelModelo DeComercioExterior = new(ComercioExterior,
        "Cuánto exporta e importa MÉXICO de un producto, con datos oficiales de DataMéxico (Secretaría de Economía), en " +
        "dólares: serie de los últimos años, crecimiento, los 10 países destino, de dónde se importa y qué estados exportan. " +
        "Úsala para «¿cuánto se exporta de…?», «¿a qué países?», «¿hay mercado para exportar…?», «¿quién nos vende…?», o para " +
        "dimensionar un sector (p. ej. muebles: «mercancia»: «muebles de madera»). Pasa «fraccion» (8506.10.03, 850610 o 8506) " +
        "o, si no la sabes, «mercancia» en palabras comunes. Son cifras del país, no de una empresa: no dice quién exporta. " +
        "Cita la fuente que trae y aclara que el año en curso viene incompleto.",
        """{"type":"object","properties":{"fraccion":{"type":"string","maxLength":20},"mercancia":{"type":"string","maxLength":200}}}""");

    private static readonly HerramientaDelModelo DeRelaciones = new(RelacionesEntreLeyes,
        "Qué artículos de LISR, RISR, LIVA, RIVA, LIEPS, CFF y RCFF tratan un TEMA («viáticos», «arrendamiento de " +
        "inmuebles», «pérdidas fiscales»), o con un artículo («ley» y «articulo»): en qué temas aparece, qué otros artículos " +
        "van con él y qué reglas de la Miscelánea/RGCE de ese año lo desarrollan. Viene de un índice temático verificado " +
        "contra el texto de la ley del EJERCICIO que pases en «anio» (el periodo que se trabaja; sin él, el actual): cada " +
        "artículo trae «estado»: vigente, movido (con «ahora»: dónde quedó ese tema en ese año), ya_no_corresponde o no_existe. " +
        "Úsala al empezar un caso para no dejar fuera artículos relacionados; luego LEE cada uno con consultar_leyes o leer_ley " +
        "antes de citarlo. Nunca cites un «movido» por su número viejo ni un «ya_no_corresponde».",
        """{"type":"object","properties":{"tema":{"type":"string","maxLength":200},"ley":{"type":"string","maxLength":20},"articulo":{"type":"string","maxLength":20},"anio":{"type":"integer","minimum":2014,"maximum":2035}}}""");

    /// <summary>El catálogo del SAT tampoco es de nadie: vale en el chat de un cliente y en el de la cartera.</summary>
    private static readonly HerramientaDelModelo DeSimulador = new(ActividadEnElSat,
        "En qué TIPO DE INGRESO pone el SAT una actividad de persona física según su simulador del cuestionario de actividades " +
        "económicas (el de la inscripción al RFC): actividad empresarial (y su subgrupo), servicios profesionales, " +
        "arrendamiento, plataformas, otros ingresos, RESICO agro; con el número y la descripción oficial del Anexo 6 de la RMF. " +
        "Úsala cuando pregunten si una actividad es servicio profesional, actividad empresarial o arrendamiento, en qué " +
        "régimen o con qué actividad se inscribe, o si lo que hace cabe en lo que tiene registrado. «actividad» como la diga " +
        "la persona («estacionamiento», «renta de local») o el número del Anexo 6. Es clasificación ADMINISTRATIVA: cítala " +
        "junto con la ley (consultar_leyes), que es la que manda.",
        """{"type":"object","properties":{"actividad":{"type":"string","minLength":1,"maxLength":200}},"required":["actividad"]}""");

    /// <summary>Las sentencias tampoco son de nadie: valen en las dos clases de conversación, como las leyes.</summary>
    private static readonly HerramientaDelModelo DeSentencias = new(ConsultarSentencias,
        "Busca en la librería de sentencias del despacho: tesis, precedentes y jurisprudencias fiscales del TFJA y de la SCJN. " +
        "Cada resultado trae la conclusión del tribunal, a quién favoreció (contribuyente, autoridad, mixto), la regla práctica, " +
        "cuándo aplica, qué documentar, los artículos que interpreta y la clave de la tesis. Úsala cuando se hable de una operación " +
        "o situación concreta (deducir un gasto, proveedores, materialidad, CFDI, revisiones del SAT, multas, devoluciones) para " +
        "tomar en cuenta cómo la han resuelto los tribunales. Describe la situación con palabras («deducción de servicios sin " +
        "evidencia de que se prestaron»). «fuente» acota a TFJA o SCJN.",
        """{"type":"object","properties":{"situacion":{"type":"string","minLength":2,"maxLength":300},"fuente":{"type":"string","enum":["TFJA","SCJN"]}},"required":["situacion"]}""");

    private static readonly string EsquemaDeAnalizarOperacion =
        "{\"type\":\"object\",\"properties\":{" +
        "\"descripcion\":{\"type\":\"string\",\"minLength\":10,\"maxLength\":600}," +
        "\"fecha\":{\"type\":\"string\",\"format\":\"date\"}," +
        "\"contraparte_tipo\":{\"type\":\"string\",\"enum\":[\"fisica\",\"moral\"]}," +
        "\"contraparte_residencia\":{\"type\":\"string\",\"maxLength\":3,\"description\":\"MEX o clave del país\"}," +
        "\"disparadores\":{\"type\":\"array\",\"items\":{\"type\":\"string\",\"enum\":[" +
        string.Join(",", AuxiliarContable.Normativa.NormativaAppService.ListaDeDisparadores.Select(d => "\"" + d.Clave + "\"")) +
        "]}}," +
        "\"supuesto\":{\"type\":\"object\",\"description\":\"El caso que plantea la persona cuando no es su perfil (o no hay cliente): " +
        "lo que dé manda sobre el perfil.\",\"properties\":{" +
        "\"tipo_persona\":{\"type\":\"string\",\"enum\":[\"fisica\",\"moral\"]}," +
        "\"regimenes\":{\"type\":\"array\",\"items\":{\"type\":\"string\"},\"description\":\"Clave o nombre: 626 RESICO, 612, 601…\"}," +
        "\"actividades\":{\"type\":\"array\",\"items\":{\"type\":\"string\"}}," +
        "\"estado\":{\"type\":\"string\"}," +
        "\"tiene_trabajadores\":{\"type\":\"boolean\"}," +
        "\"ejercicio\":{\"type\":\"integer\",\"minimum\":2014,\"maximum\":2030}}}" +
        "},\"required\":[\"descripcion\"]}";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    private readonly IPerfilFiscalAppService _perfiles;
    private readonly IBovedaAppService _boveda;
    private readonly ICarteraAppService _cartera;
    private readonly IOrganizacionAppService _organizaciones;
    private readonly IInvitacionAppService _invitaciones;
    private readonly IMotorFiscal _motor;
    private readonly IBancosAppService _bancos;
    private readonly ConsultasDelAsistente _consultas;
    private readonly ISolicitudesAppService _solicitudes;
    private readonly RevisorDeClaves _claves;
    private readonly Autorizador _autorizador;
    private readonly IRepository<Organizacion, Guid> _organizacionesRepo;
    private readonly IRepository<AuxiliarContable.MiNegocio.AcercaDelNegocio, Guid> _acercaDelNegocio;
    private readonly IRepository<AuxiliarContable.MiNegocio.LoQueCuenta, Guid> _loQueCuenta;
    private readonly AuxiliarContable.Permisos.IPermisosAppService _permisos;
    private readonly AuxiliarContable.MiNegocio.IdentificadorDeTerceros _identificador;
    private readonly AuxiliarContable.MiNegocio.IAcercaDelNegocioAppService _acercaDelServicio;
    private readonly IAsyncQueryableExecuter _async;
    private readonly AuxiliarContable.MiNegocio.IMiNegocioAppService _negocio;

    public HerramientasDelAsistente(
        IPerfilFiscalAppService perfiles,
        IBovedaAppService boveda,
        ICarteraAppService cartera,
        IOrganizacionAppService organizaciones,
        IInvitacionAppService invitaciones,
        IMotorFiscal motor,
        IBancosAppService bancos,
        ConsultasDelAsistente consultas,
        ISolicitudesAppService solicitudes,
        RevisorDeClaves claves,
        Autorizador autorizador,
        IRepository<Organizacion, Guid> organizacionesRepo,
        IAsyncQueryableExecuter ejecutor,
        AuxiliarContable.MiNegocio.IMiNegocioAppService negocio,
        IRepository<AuxiliarContable.MiNegocio.AcercaDelNegocio, Guid> acercaDelNegocio,
        AuxiliarContable.MiNegocio.IAcercaDelNegocioAppService acercaDelServicio,
        IRepository<AuxiliarContable.MiNegocio.LoQueCuenta, Guid> loQueCuenta,
        AuxiliarContable.MiNegocio.IdentificadorDeTerceros identificador,
        AuxiliarContable.Permisos.IPermisosAppService permisos)
    {
        _permisos = permisos;
        _identificador = identificador;
        _loQueCuenta = loQueCuenta;
        _acercaDelServicio = acercaDelServicio;
        _acercaDelNegocio = acercaDelNegocio;
        _negocio = negocio;
        _autorizador = autorizador;
        _organizacionesRepo = organizacionesRepo;
        _async = ejecutor;
        _claves = claves;
        _solicitudes = solicitudes;
        _consultas = consultas;
        _motor = motor;
        _bancos = bancos;
        _invitaciones = invitaciones;
        _organizaciones = organizaciones;
        _perfiles = perfiles;
        _boveda = boveda;
        _cartera = cartera;
    }

    /// <summary>
    /// Las que puede usar quien escribe: sin permiso de cambiar, solo las de consulta. Invitar, solo
    /// el equipo con permiso de dar de alta personas (el servicio lo vuelve a exigir).
    /// </summary>
    public static IReadOnlyList<HerramientaDelModelo> Disponibles(bool puedeEditar, bool puedeInvitar = false, bool esEquipo = false)
    {
        var lista = new List<HerramientaDelModelo>
        {
            new(ConsultarPerfil,
                "Devuelve el perfil fiscal del cliente activo: cada dato con su valor, de dónde salió (constancia, cliente, despacho) " +
                "y si ya está confirmado. Úsala antes de preguntar algo para no repetir preguntas.",
                """{"type":"object","properties":{}}"""),
            new(ResumenDeDocumentos,
                "Cuántos documentos tiene el cliente activo por año, mes y tipo. Úsala para «¿qué me falta?» o para detectar meses " +
                "sin documentos. No da montos: los documentos aún no se leen.",
                """{"type":"object","properties":{}}"""),
            new(BuscarDocumentos,
                "Busca en la bóveda del cliente activo. Filtros opcionales: año, mes (1-12), tipo y texto (parte del nombre del archivo). " +
                "Devuelve hasta 20 documentos, los más recientes primero, y cuántos hay en total.",
                """
                {"type":"object","properties":{
                  "anio":{"type":"integer","minimum":2000,"maximum":2100},
                  "mes":{"type":"integer","minimum":1,"maximum":12},
                  "tipo":{"type":"string","enum":["cfdi","estado_de_cuenta","ticket","comprobante_de_pago","control_interno","constancia","otro"]},
                  "texto":{"type":"string"}}}
                """),
            new(EncuadrarPregunta,
                "ÚSALA PRIMERO con cualquier pregunta de dinero, deducciones, ingresos o permisos del cliente («¿cuánto gasté de " +
                "dulces?», «¿por qué la gasolina no fue deducible?», «compré un refrigerador, ¿es deducible?», «quiero comprar un " +
                "carro», «¿por qué salieron altos mis ingresos?»). Con su perfil (giro, régimen, tipo de persona) dice qué quiere " +
                "saber, de qué objeto habla y QUÉ ES ESO PARA ÉL (mercancía que revende, insumo, activo fijo, gasto, gasto personal, " +
                "deducción personal), cómo se deduce en su régimen, requisitos, artículos a leer, cómo buscarlo en sus operaciones " +
                "(términos y periodo para buscar_operaciones) y SOLO los datos que faltan y cambian la respuesta (preguntar_antes). " +
                "Si preguntar_antes viene vacío, NO digas que faltan datos: trabaja la respuesta. Pásale la pregunta tal cual.",
                """{"type":"object","properties":{"pregunta":{"type":"string","minLength":2,"maxLength":600}},"required":["pregunta"]}"""),
            DeBuscarClave,
            DeRevisarClaves,
            DeGenerarArchivo,
            DeImpuestosEstatales,
            DeProyectarNomina,
            DeCalcularRecargos,
            new(BuscarOperaciones,
                "Busca en las operaciones del cliente activo (cada una junta su factura, su pago y su control interno). Filtros " +
                "opcionales: texto (proveedor o cliente, concepto, UUID o referencia del pago), terminos (varias palabras: trae las " +
                "que tengan CUALQUIERA, p. ej. [\"gasolina\",\"magna\",\"pemex\"]), año, mes, importe mínimo y máximo, " +
                "sentido (entrada = cobros e ingresos, salida = pagos y gastos) y falta (factura, pago o control: las que no tienen " +
                "esa parte). Devuelve hasta 20, las más recientes, con su id y si la factura y el pago están ligados, y la SUMA de " +
                "TODAS las que coinciden (importeTotal y cuánto de eso no tiene factura): con eso contestas «¿cuánto gasté de…?». " +
                "Úsala para «¿ya se pagó la factura de Telmex?», «¿qué gastos de octubre no tienen factura?» o «dame los datos de …».",
                """
                {"type":"object","properties":{
                  "texto":{"type":"string","maxLength":100},
                  "terminos":{"type":"array","maxItems":10,"items":{"type":"string","minLength":2,"maxLength":40}},
                  "anio":{"type":"integer","minimum":2000,"maximum":2100},
                  "mes":{"type":"integer","minimum":1,"maximum":12},
                  "importe_minimo":{"type":"number","minimum":0},
                  "importe_maximo":{"type":"number","minimum":0},
                  "sentido":{"type":"string","enum":["entrada","salida"]},
                  "falta":{"type":"string","enum":["factura","pago","control"]}}}
                """),
            new(ExplicarOperacion,
                "Explica UNA operación o factura: sus tres partes (factura, pago, control interno) con su estado y motivo, y el PORQUÉ " +
                "que dejó el sistema: si el gasto se dedujo o no y cuánto, con cada motivo, la hipótesis, el ARTÍCULO y cómo " +
                "corregirlo; y lo que encontró la revisión contable. Pásale el id que dio buscar_operaciones o el UUID de la factura. " +
                "Úsala para «¿por qué esta factura es no deducible?» o «¿por qué no se tomó este gasto?». Cita el artículo que trae; " +
                "si quieres el texto de la ley, consúltalo después con consultar_leyes.",
                """{"type":"object","properties":{"operacionId":{"type":"string","format":"uuid"},"uuid":{"type":"string","maxLength":40}}}"""),
            new(LeyesQueLeAplican,
                "Las leyes estatales y reglamentos municipales que le aplican al cliente por su domicilio y su actividad: por qué, " +
                "qué le piden, si la tenemos, si no la tenemos (no la encontramos en línea), si la rige la ley estatal, qué otros " +
                "reglamentos tratan el tema cuando no hay uno propio y lo que ya subió a «Mis leyes». «tema» filtra (licencia, " +
                "protección civil, anuncios, predial…). Si «faltaMunicipio» viene, NO sabes el municipio: pregúntalo con su estado y " +
                "vuelve a llamarla con «estado» y «municipio» (los que dijo la persona sustituyen a los del domicilio).",
                """{"type":"object","properties":{"tema":{"type":"string","maxLength":60},"estado":{"type":"string","minLength":2,"maxLength":60},"municipio":{"type":"string","minLength":2,"maxLength":80}}}"""),
            new(BuscarEnMisLeyes,
                "Busca en las leyes y reglamentos que el cliente subió a «Mis leyes» los artículos que tratan el tema y te da su " +
                "texto para contestar con la cita (ley, artículo, página). Úsala cuando la pregunta es de un reglamento municipal o " +
                "ley estatal que él te pasó, y después de que diga que ya lo subió. «texto»: lo que buscas, con palabras de la ley.",
                """{"type":"object","properties":{"texto":{"type":"string","minLength":3,"maxLength":300}},"required":["texto"]}"""),
            new(PasarAMisLeyes,
                "Pasa a «Mis leyes» una ley estatal o reglamento municipal en PDF que la persona te mandó por el chat (con el clip), " +
                "para que se lea y la puedas consultar con buscar_en_mis_leyes. «archivo»: el nombre del PDF tal como llegó. Di de " +
                "qué estado y, si es municipal, de qué municipio (los de la plática; si no los sabes, pregúntalos). «materia»: de qué " +
                "trata (anuncios, protección civil, hacienda…). Úsala cuando te manden un PDF que es una ley o un reglamento, AUNQUE " +
                "al subirlo diga «estado de cuenta» u «otro» (el clip adivina el tipo por el nombre del archivo): la herramienta " +
                "corrige el tipo. También sirve con un PDF que mandó antes en la plática. Nunca digas que no pudiste pasarlo sin " +
                "haberla llamado; si falla, di el motivo que te dio.",
                """{"type":"object","properties":{"archivo":{"type":"string","minLength":2,"maxLength":255},"ambito":{"type":"string","enum":["estatal","municipal"]},"estado":{"type":"string","minLength":2,"maxLength":60},"municipio":{"type":"string","minLength":2,"maxLength":80},"materia":{"type":"string","maxLength":60}},"required":["archivo","ambito","estado"]}"""),
            new(AnalizarOperacion,
                "Arma lo que hay que revisar de una operación que el cliente PIENSA hacer o ya hizo («voy a comprar una camioneta», " +
                "«me van a pagar desde Estados Unidos», «quiero rentar un local»): con su perfil fiscal, el índice de leyes saca el " +
                "núcleo fiscal, las leyes que activa su perfil (y las descartadas con su motivo), las PREGUNTAS OBLIGATORIAS que hay " +
                "que resolver (chispazos) con sus fuentes, los artículos que aplican y fragmentos de la ley. Úsala para orientar " +
                "ANTES de operar: requisitos para deducir, retenciones, IVA, a nombre de quién facturar. Razona con lo que trae, " +
                "cita ley y artículo, y pregunta lo que los chispazos dejan abierto. descripcion: qué, con quién, monto aproximado " +
                "y cómo se pagaría. disparadores: los que la persona dijo y los que el caso implica aunque no los diga (pagar " +
                "sueldos = trabajadores; cobrar en efectivo = efectivo; vender inmuebles, autos, joyas o arrendar = posible " +
                "actividad_vulnerable). ÚSALA TAMBIÉN para un CASO o una PROYECCIÓN con varias contribuciones («si una persona " +
                "física RESICO gana 5 millones y tiene 5 trabajadores…»): amarra todas las leyes que aplican, incluidas las que la " +
                "persona no mencionó. Si el caso no es su perfil (o no hay cliente), pásalo en «supuesto».",
                EsquemaDeAnalizarOperacion),
            DeTarifa,
            DeSimulador,
            DeComercioExterior,
            DeRelaciones,
            DeLeerLey,
            new(Solicitar,
                "Deja una SOLICITUD registrada. Si escribe el cliente, va al despacho: un cambio o corrección que él no puede " +
                "hacer (su contabilidad la cambia el despacho), o una aclaración. Si escribe el despacho, va al cliente: un " +
                "documento, un dato o una aclaración. tipo: cambio, documento o aclaracion. texto: qué se pide y por qué, claro y " +
                "completo para quien lo lea sin la plática (montos, fechas, UUID si los hay). operacionId si es sobre una " +
                "operación. Úsala SOLO después de proponerle el texto a la persona y que diga que sí.",
                """{"type":"object","properties":{"tipo":{"type":"string","enum":["cambio","documento","aclaracion"]},"texto":{"type":"string","minLength":5,"maxLength":1000},"operacionId":{"type":"string","format":"uuid"}},"required":["tipo","texto"]}"""),
            new(VerSolicitudes,
                "Las solicitudes del cliente activo (al despacho y del despacho), las pendientes primero, con su respuesta si ya " +
                "se atendió. Úsala para «¿qué me pidió el despacho?», «¿ya vieron lo que pedí?».",
                """{"type":"object","properties":{"solo_pendientes":{"type":"boolean"}}}"""),
            new(ResolverSolicitud,
                "Marca una solicitud como atendida o rechazada, con una respuesta (rechazar exige decir por qué). Lo que el " +
                "cliente le pidió al despacho solo lo resuelve el despacho; lo que el despacho le pidió al cliente, el cliente " +
                "(p. ej. «ya subí el estado de cuenta»). Úsala SOLO cuando la persona lo diga.",
                """{"type":"object","properties":{"solicitudId":{"type":"string","format":"uuid"},"estado":{"type":"string","enum":["atendida","rechazada"]},"respuesta":{"type":"string","maxLength":1000}},"required":["solicitudId","estado"]}"""),
            new(ProveedoresDelCliente,
                "Los proveedores del cliente activo, de sus pólizas (como en «Mi negocio › Proveedores»): a quién le compra, cuánto en el año " +
                "(sin IVA), qué % de sus compras pesa cada uno, qué le compra (lo que vende o fabrica, gasto, activo fijo), qué parte " +
                "es a crédito, en cuántos días le paga, cuánto le debe y si está en la lista 69-B del SAT. Con «rfc», la ficha de uno: " +
                "antigüedad del saldo, compras y pagos de los últimos 12 meses, en qué cuentas quedó lo comprado y sus operaciones. " +
                "Úsala para «¿a quién le compro más?», «¿cuánto le debo a…?», «¿mi proveedor es confiable?», «¿le pago a tiempo?». " +
                "Con «productos»: true, el PRECIO de cada producto (de los conceptos de sus facturas de compra, 12 meses): precio " +
                "unitario promedio, mínimo, máximo, primero y último, el de cada proveedor y cuál es el mejor, lo que habría " +
                "ahorrado comprando al mejor, y la referencia anónima de otros clientes del despacho (mediana y rango, solo con 5 o " +
                "más clientes y ninguno con más de la mitad del importe; nunca digas ni insinúes quiénes son). Úsala para «¿le compro caro?», «¿quién me lo da más barato?», «¿cuánto ha subido…?».",
                """{"type":"object","properties":{"rfc":{"type":"string","maxLength":13},"productos":{"type":"boolean"},"anio":{"type":"integer","minimum":2000,"maximum":2100},"mes":{"type":"integer","minimum":1,"maximum":12}}}"""),
            new(ClientesDelNegocio,
                "Los CLIENTES del negocio del cliente activo (a quién le vende), de sus pólizas: cuánto le vende a cada uno en el " +
                "año (sin IVA), qué % de sus ventas pesa cada uno, qué parte es a crédito, en cuántos días le pagan, cuánto le " +
                "deben, cuánto con más de 90 días (cartera vencida) y si están en la lista 69-B. Con «rfc», la ficha de uno " +
                "(antigüedad de lo que debe, ventas y cobros de 12 meses, operaciones). Con «productos»: true, qué vende y a qué " +
                "precio a cada cliente. Úsala para «¿quién me debe?», «¿quién me paga tarde?», «¿de quién dependo?», «¿a quién le " +
                "vendo más barato?».",
                """{"type":"object","properties":{"rfc":{"type":"string","maxLength":13},"productos":{"type":"boolean"},"anio":{"type":"integer","minimum":2000,"maximum":2100},"mes":{"type":"integer","minimum":1,"maximum":12}}}"""),
            new(BancosDelNegocio,
                "El DINERO del negocio del cliente activo, de su contabilidad: saldo de caja y bancos, entradas y salidas de cada " +
                "mes, a dónde se va (proveedores, nómina, impuestos, gastos, créditos…) y de dónde viene, para cuántos días alcanza, " +
                "comisiones e intereses bancarios, cuánto debe a proveedores y cuánto le deben sus clientes (y lo vencido); y de la " +
                "última conciliación, cada cuenta bancaria con su saldo y los movimientos que no tienen factura; la proyección de las " +
                "próximas 13 semanas al ritmo de los últimos tres meses (y si el cliente principal comprara la mitad) y la utilidad de " +
                "operación mensual para medir cuánto pago de crédito aguanta (cobertura DSCR de referencia 1.25; habla en neutral: «si " +
                "te prestan X a Y % por N meses, pagarías Z», sin recomendar bancos). Úsala para «¿me alcanza para pagar?», «¿cuánto " +
                "crédito puedo pedir?», «¿cómo voy a estar en tres meses?», «¿a dónde se va mi dinero?», «¿cuánto pago de comisiones?», «¿qué depósitos no tienen factura?».",
                """{"type":"object","properties":{"anio":{"type":"integer","minimum":2000,"maximum":2100},"mes":{"type":"integer","minimum":1,"maximum":12}}}"""),
            new(PermisosDelNegocio,
                "Los PERMISOS, licencias y trámites que le tocan al negocio del cliente activo por su giro y su municipio (por ahora " +
                "Morelos, los 36 municipios): licencia de funcionamiento, protección civil, uso de suelo, ecología, sanitario, licencia " +
                "de alcohol (nueva y refrendo) con su costo en UMA y pesos y el artículo de la Ley de Ingresos 2026 del municipio; y las " +
                "obligaciones estatales (programa interno de protección civil, simulacros, impacto ambiental, ISN, impuestos al " +
                "alcohol, hospedaje…). El giro sale de la actividad de su constancia y el municipio de su domicilio; «giro» (clave) y " +
                "«municipio» (clave INEGI o nombre) consultan otro. Úsala para «¿qué permisos necesito?», «¿cuánto cuesta abrir…?», " +
                "«¿necesito licencia de alcohol?». Las cifras son de la ley; el giro lo asigna el sistema: di que lo confirme en el municipio.",
                """{"type":"object","properties":{"giro":{"type":"string","maxLength":20},"municipio":{"type":"string","maxLength":60}}}"""),
            new(MarcarGobierno,
                "GUARDA que un cliente del negocio ES o NO ES gobierno, solo si el usuario lo dice expresamente (no hay padrón oficial " +
                "y el sistema lo adivina por el nombre). nivel: federal, estatal, municipal, paraestatal (Pemex, CFE…), publico, «no», " +
                "o vacío para volver a lo automático. Devuelve las ventas a gobierno recalculadas.",
                """{"type":"object","properties":{"rfc":{"type":"string","minLength":12,"maxLength":13},"nivel":{"type":"string","enum":["federal","estatal","municipal","paraestatal","publico","no",""]}},"required":["rfc","nivel"]}"""),
            new(GuardarPermiso,
                "GUARDA un permiso, licencia o multa que el usuario te DICE en el chat (solo si lo dice expresamente): clave del " +
                "catálogo de permisos_del_negocio (M-FUNC, M-PC, M-SUELO, M-AMB, M-SANIT, M-ALC, E12…), OTRO con «nombre», o MULTA " +
                "(multa o sello: «vence» = fecha en que se lo notificaron; hay 15 días para el recurso). Fechas AAAA-MM-DD. Si lo " +
                "dice el despacho queda confirmado; si es el cliente, el despacho lo confirma después. Devuelve cómo quedó el calendario.",
                """{"type":"object","properties":{"clave":{"type":"string","maxLength":10},"nombre":{"type":"string","maxLength":200},"folio":{"type":"string","maxLength":60},"emitido":{"type":"string","format":"date"},"vence":{"type":"string","format":"date"},"nota":{"type":"string","maxLength":500},"atendida":{"type":"boolean"}},"required":["clave"]}"""),
            new(RiesgosDelNegocio,
                "El MAPA DE RIESGOS del negocio del cliente activo: un semáforo (rojo, ámbar, verde, sin datos) de liquidez a 13 " +
                "semanas, capacidad de pago, dependencia de clientes y de proveedores, tipo de cambio, lista 69-B, cobranza vencida, " +
                "pagos atrasados a proveedores, facturas posiblemente duplicadas, seguros y pagos recurrentes sin contrato; cada uno " +
                "con su señal y qué hacer, lo rojo primero. Úsala para «¿qué riesgos tengo?», «¿qué debo atender primero?», «¿cómo " +
                "está mi negocio?». Habla de las 3 a 5 casillas rojas o ámbar con su plan; los umbrales son de método del despacho.",
                """{"type":"object","properties":{"anio":{"type":"integer","minimum":2000,"maximum":2100},"mes":{"type":"integer","minimum":1,"maximum":12}}}"""),
            new(InventariosDelNegocio,
                "El INVENTARIO del negocio del cliente activo, de su contabilidad y sus CFDI: saldo de inventarios (115) por " +
                "subcuenta y la estimación de obsoletos (116), entradas y salidas por mes, costo de ventas, ventas y margen bruto, " +
                "rotación y días de inventario, el ciclo del dinero (días de inventario + cobro − pago) y los productos que compra y " +
                "vende con su costo, precio, margen, existencia estimada y los de lento movimiento (más de 90 días sin venderse). " +
                "Úsala para «¿cuánto tengo en mercancía?», «¿qué no se vende?», «¿cuánto gano por producto?», «¿compro de más?».",
                """{"type":"object","properties":{"anio":{"type":"integer","minimum":2000,"maximum":2100},"mes":{"type":"integer","minimum":1,"maximum":12}}}"""),
            new(ResultadosDelNegocio,
                "El ESTADO DE RESULTADOS del negocio del cliente activo, de su contabilidad, con la estructura de la NIF B-3 (por " +
                "función): ventas netas, costo de ventas, utilidad bruta, gastos generales, otros ingresos y gastos, utilidad de " +
                "operación, resultado integral de financiamiento, impuestos a la utilidad y utilidad neta; del mes y acumulado del " +
                "año, con su % sobre ventas, y cada renglón con sus NIF, rubros y cuentas. Úsala para «¿cuánto gané?», «¿cuál es mi " +
                "margen?», «¿en qué gasto más?», «¿por qué bajó mi utilidad?».",
                """{"type":"object","properties":{"anio":{"type":"integer","minimum":2000,"maximum":2100},"mes":{"type":"integer","minimum":1,"maximum":12}}}"""),
            new(FlujosDelNegocio,
                "El ESTADO DE FLUJOS DE EFECTIVO del negocio del cliente activo (NIF B-2), de sus pólizas: efectivo al inicio, " +
                "actividades de operación (cobros a clientes, pagos a proveedores, a empleados, impuestos), de inversión (activo " +
                "fijo, intangibles, inversiones) y de financiamiento (préstamos, intereses, aportaciones, dividendos y retiros), el " +
                "efectivo excedente o a obtener, el incremento neto y el efectivo al final; cada concepto con sus pólizas, y la " +
                "conciliación por el método indirecto. Úsala para «¿de dónde salió y a dónde se fue mi dinero?», «¿mi operación " +
                "genera efectivo?», «¿por qué tengo utilidad y no tengo dinero?».",
                """{"type":"object","properties":{"anio":{"type":"integer","minimum":2000,"maximum":2100},"mes":{"type":"integer","minimum":1,"maximum":12}}}"""),
            new(CapitalDelNegocio,
                "El ESTADO DE CAMBIOS EN EL CAPITAL CONTABLE del negocio del cliente activo (NIF B-4), de sus pólizas: por cada " +
                "rubro del capital (capital social, aportaciones para futuros aumentos, prima, reservas, resultados acumulados y " +
                "ORI), los saldos al inicio, los ajustes de años anteriores, los movimientos de los dueños (aportaciones, reembolsos, " +
                "dividendos, capitalizaciones), los de reservas, el resultado integral y los saldos finales, que son el capital del " +
                "balance; cada renglón con sus pólizas. Úsala para «¿cuánto han aportado los socios?», «¿cuánto se ha repartido?», " +
                "«¿por qué cambió mi capital?», «¿tengo la reserva legal?».",
                """{"type":"object","properties":{"anio":{"type":"integer","minimum":2000,"maximum":2100},"mes":{"type":"integer","minimum":1,"maximum":12}}}"""),
            new(NotasDelNegocio,
                "Las NOTAS A LOS ESTADOS FINANCIEROS del cliente activo, armadas con sus cuatro estados: bases de preparación, " +
                "políticas contables por NIF, la integración de cada rubro del balance con su comparativo del año anterior, el " +
                "capital, el resultado, los impuestos a la utilidad, el flujo y los hechos posteriores; cada nota con lo que falta " +
                "completar y los avisos por revisar antes de entregar. Úsala para «¿qué le falta a mis estados financieros?», " +
                "«arma las notas», «¿qué tengo que revelar?».",
                """{"type":"object","properties":{"anio":{"type":"integer","minimum":2000,"maximum":2100},"mes":{"type":"integer","minimum":1,"maximum":12}}}"""),
            new(ActividadesDelNegocio,
                "El ESTADO DE ACTIVIDADES del cliente activo si es persona moral con fines no lucrativos (NIF B-16): por cada tipo de " +
                "patrimonio (no restringido, restringido temporal y permanentemente) los ingresos (donativos aparte), aportaciones de " +
                "patrocinadores, reclasificaciones, costos y gastos y el cambio neto; el patrimonio al inicio y al final, con sus " +
                "pólizas y las restricciones declaradas. Úsala para «¿cuánto nos donaron?», «¿en qué se gastó?», «¿cómo va el patrimonio?».",
                """{"type":"object","properties":{"anio":{"type":"integer","minimum":2000,"maximum":2100},"mes":{"type":"integer","minimum":1,"maximum":12}}}"""),
            new(DeclararRestricciones,
                "GUARDA lo que el usuario te DICE de una no lucrativa, solo cuando lo dice expresamente en el chat: qué cuentas (o " +
                "prefijos, p. ej. «302.04» o «401.31.02») son de patrimonio restringido temporalmente o permanentemente por " +
                "disposición del donante, y qué cuentas de gasto son de servicios por programas (lo demás es apoyo). Cambia solo lo " +
                "que mandes; devuelve cómo quedó.",
                """{"type":"object","properties":{"agregar_temporal":{"type":"string","maxLength":20},"agregar_permanente":{"type":"string","maxLength":20},"agregar_programa":{"type":"string","maxLength":20},"quitar":{"type":"string","maxLength":20},"nota":{"type":"string","maxLength":500}}}"""),
            new(CompletarNota,
                "GUARDA en las notas a los estados financieros lo que el usuario te DICE para un punto «por completar», solo cuando " +
                "lo dice expresamente en el chat (la actividad, quién autorizó la emisión y cuándo, la fórmula de costo de los " +
                "inventarios…). clave: la del punto, tal como la trae notas_a_los_estados en porCompletar. texto: redáctalo como " +
                "nota formal con lo que dijo, sin agregar datos; vacío lo borra. Lo que no es de cada ejercicio se arrastra a los siguientes.",
                """{"type":"object","properties":{"anio":{"type":"integer","minimum":2000,"maximum":2100},"clave":{"type":"string","maxLength":60},"texto":{"type":"string","maxLength":4000}},"required":["clave","texto"]}"""),
            new(RentasDelNegocio,
                "Las RENTAS que paga el negocio del cliente activo, de su contabilidad: cada arrendador con su renta vigente, cuánto " +
                "subió en doce meses, los meses sin renta registrada, el IVA, las retenciones de ISR e IVA hechas contra las que tocan " +
                "(persona moral que paga a persona física: 10 % ISR o 1.25 % RESICO y 2/3 del IVA), lo que se le debe, el depósito en " +
                "garantía, la lista 69-B y sus pólizas. Úsala para «¿cuánto pago de renta?», «¿retuve bien?», «¿me falta alguna factura de renta?».",
                """{"type":"object","properties":{"anio":{"type":"integer","minimum":2000,"maximum":2100},"mes":{"type":"integer","minimum":1,"maximum":12}}}"""),
            new(DeclararRentas,
                "GUARDA lo que el usuario te DICE de sus rentas, solo cuando lo dice expresamente en el chat: quién es su arrendador " +
                "(RFC, nombre, local o sucursal, y si es familiar, socio —participa en la administración, el control o el capital— o " +
                "empresa de su grupo), en qué cuenta contable registra la renta, o que no paga renta (propio: el local es suyo; casa: el " +
                "negocio está en su casa; prestado). sin_renta «ninguno» borra el motivo. Cambia solo lo que mandes; devuelve cómo quedó.",
                """{"type":"object","properties":{"agregar_arrendador":{"type":"object","properties":{"rfc":{"type":"string","maxLength":13},"nombre":{"type":"string","maxLength":200},"local":{"type":"string","maxLength":80},"relacion":{"type":"string","enum":["ninguna","familiar","socio","grupo"]}},"required":["rfc"]},"quitar_arrendador":{"type":"string","maxLength":13},"agregar_cuenta":{"type":"string","maxLength":20},"quitar_cuenta":{"type":"string","maxLength":20},"sin_renta":{"type":"string","enum":["propio","casa","prestado","ninguno"]},"nota":{"type":"string","maxLength":500}}}"""),
            DeLeyes,
            DeSentencias,
        };

        if (puedeEditar)
        {
            lista.Add(new(AmarrarOperaciones,
                "Junta dos operaciones que son la misma: la factura que subió después con su pago (transferencia, movimiento del " +
                "banco) que subió antes, o al revés. «operacion» y «con» son los id que da buscar_operaciones. Úsala SOLO cuando la " +
                "persona confirme cuál es («sí, es de la transferencia del día 1»); nunca adivines entre dos.",
                """{"type":"object","properties":{"operacion":{"type":"string"},"con":{"type":"string"}},"required":["operacion","con"]}"""));
            var claves = string.Join(",", CamposDelPerfil.Todos.Select(c => $"\"{c.Clave}\""));
            lista.Add(new(GuardarDato,
                "Guarda un dato del perfil que la persona te dijo. Queda confirmado y con su origen. Formatos: fechas AAAA-MM-DD; " +
                "sí/no como «si» o «no»; listas (bancos, regímenes…) como arreglo JSON en texto, p. ej. [\"BBVA\",\"Banorte\"]; " +
                "tipo_persona «fisica» o «moral». Si devuelve error, explícaselo a la persona y pregunta de nuevo.",
                $$$"""{"type":"object","properties":{"campo":{"type":"string","enum":[{{{claves}}}]},"valor":{"type":"string"}},"required":["campo","valor"]}"""));
            lista.Add(new(AnotarDelNegocio,
                "Agrega a «Mi negocio» (lo que el cliente cuenta de su negocio y que tú lees en cada plática) algo NUEVO que te " +
                "contó: a qué se dedica, qué vende y a quién, cómo le pagan, local, trabajadores, vehículos, planes o preocupaciones. " +
                "En una o dos frases claras, en tercera persona («Vende principalmente en Mercado Libre»). No repitas lo que ya está " +
                "ni guardes contraseñas, tarjetas, cuentas bancarias ni datos de otras personas. Si algo cambió, «reemplazar» con " +
                "el texto completo corregido.",
                """{"type":"object","properties":{"agregar":{"type":"string","maxLength":1500},"reemplazar":{"type":"string","maxLength":8000}}}"""));
            lista.Add(new(ConfirmarDato,
                "Marca como correcto un dato que ya está en el perfil SOLO cuando la persona te dijo explícitamente que es correcto.",
                $$$"""{"type":"object","properties":{"campo":{"type":"string","enum":[{{{claves}}}]}},"required":["campo"]}"""));
        }

        if (puedeInvitar)
        {
            lista.Add(new(InvitarPersona,
                "Manda por correo una invitación para que una persona entre a la app como parte del cliente activo. papel: " +
                "«dueño» (además invita a otros de su negocio), «miembro» (sube documentos y platica) o «lector» (solo consulta). " +
                "Úsala SOLO después de que la persona confirme el correo exacto y el papel que le propusiste.",
                """{"type":"object","properties":{"email":{"type":"string","format":"email","maxLength":256},"papel":{"type":"string","enum":["dueño","miembro","lector"]}},"required":["email","papel"]}"""));
        }

        // Quién entra a este cliente: lo administra el despacho (el servicio de Organizaciones lo exige).
        if (esEquipo)
        {
            lista.Add(new(DescargaDelSat,
                "Descarga Masiva del SAT con la e.firma guardada del cliente (servicio oficial, sin contraseña en el chat). " +
                "«pedir»: las facturas emitidas y/o recibidas de un mes (anio, mes); el SAT las arma en minutos u horas y se bajan " +
                "solas a la bóveda; después se recalculan solos los impuestos y la contabilidad. «ver»: pregunta ya al SAT cómo " +
                "van y baja lo listo. «facturas_de_los_pagos»: busca qué facturas pagan los complementos de pago de ese mes y no " +
                "están (una PPD de meses anteriores) y las pide al SAT. Úsala cuando digan «descarga las facturas de noviembre», " +
                "«¿ya bajaron?». Si trae «problema» (sin e.firma, sin consentimiento, vencida), dilo y explica que la e.firma se " +
                "sube en Credenciales del cliente y que la contraseña la escribe la persona ahí, NUNCA en el chat.",
                """{"type":"object","properties":{"accion":{"type":"string","enum":["pedir","ver","facturas_de_los_pagos"]},"anio":{"type":"integer","minimum":2014,"maximum":2100},"mes":{"type":"integer","minimum":1,"maximum":12},"emitidas":{"type":"boolean"},"recibidas":{"type":"boolean"}},"required":["accion"]}"""));
            lista.Add(new(ConciliarMes,
                "Concilia los estados de cuenta del cliente activo contra sus facturas (XML) de un mes, con el motor fiscal del " +
                "despacho: si cada estado de cuenta cuadra con lo que imprime el banco, cuántos movimientos tienen factura, cuáles " +
                "no (depósitos sin factura emitida, pagos sin factura recibida), facturas sin movimiento y alertas (forma de pago " +
                "mal, PUE pagada en otro mes). Tarda unos segundos. Úsala para «¿qué falta conciliar de octubre?».",
                """{"type":"object","properties":{"anio":{"type":"integer","minimum":2000,"maximum":2100},"mes":{"type":"integer","minimum":1,"maximum":12}},"required":["anio","mes"]}"""));
            lista.Add(new(PolizasDelMes,
                "Solo despacho. Las pólizas guardadas del cliente activo de un mes (cuentas, debe y haber), cuántas operaciones " +
                "detuvo la revisión y los pendientes de cierre. «texto» filtra por concepto, UUID, nombre de cuenta o número de cuenta. " +
                "No las genera: lee las que hay.",
                """{"type":"object","properties":{"anio":{"type":"integer","minimum":2000,"maximum":2100},"mes":{"type":"integer","minimum":1,"maximum":12},"texto":{"type":"string","maxLength":60}},"required":["anio","mes"]}"""));
            lista.Add(new(ImpuestosDelMes,
                "Solo despacho. El pago provisional de ISR e IVA guardado del cliente activo de un mes: régimen, artículo con que se " +
                "calculó, ISR e IVA a pagar o a favor, cada renglón del papel de trabajo con su fundamento, cuántos gastos no se " +
                "consideraron, avisos y supuestos. No recalcula: dice si está por actualizarse.",
                """{"type":"object","properties":{"anio":{"type":"integer","minimum":2000,"maximum":2100},"mes":{"type":"integer","minimum":1,"maximum":12}},"required":["anio","mes"]}"""));
            lista.Add(new(PersonasDelCliente,
                "Las personas con acceso al cliente activo: nombre, correo y papel (dueño, miembro, lector). Los «userId» no se enseñan.",
                """{"type":"object","properties":{}}"""));
            lista.Add(new(CambiarPapel,
                "Cambia el papel de una persona del cliente activo (dueño, miembro o lector). SOLO tras confirmar con quien te escribe.",
                """{"type":"object","properties":{"userId":{"type":"string","format":"uuid"},"papel":{"type":"string","enum":["dueño","miembro","lector"]}},"required":["userId","papel"]}"""));
            lista.Add(new(QuitarPersona,
                "Quita el acceso de una persona al cliente activo (su cuenta sigue existiendo). SOLO tras confirmar nombre y correo con quien te escribe.",
                """{"type":"object","properties":{"userId":{"type":"string","format":"uuid"}},"required":["userId"]}"""));
        }

        return lista;
    }

    /// <summary>Etiqueta corta de lo que hizo una herramienta, para enseñarla en la conversación.</summary>
    public static string? Describir(BloqueDeUsoDeHerramienta uso)
    {
        string Etiqueta() =>
            uso.Entrada.ValueKind == JsonValueKind.Object && uso.Entrada.TryGetProperty("campo", out var c) && c.GetString() is { } clave
                ? CamposDelPerfil.Buscar(clave)?.Etiqueta ?? clave
                : "?";

        return uso.Nombre switch
        {
            GuardarDato => $"Guardó: {Etiqueta()}",
            ConfirmarDato => $"Confirmó: {Etiqueta()}",
            CrearCliente when uso.Entrada.ValueKind == JsonValueKind.Object && uso.Entrada.TryGetProperty("nombre", out var n) =>
                $"Dio de alta al cliente: {n.GetString()}",
            InvitarPersona when uso.Entrada.ValueKind == JsonValueKind.Object && uso.Entrada.TryGetProperty("email", out var e) =>
                $"Invitó a {e.GetString()}",
            CambiarPapel => "Cambió el papel de una persona",
            QuitarPersona => "Quitó el acceso a una persona",
            GenerarArchivo => null,
            ImpuestosEstatales => "Consultó los impuestos del estado",
            ProyectarNomina => "Calculó la nómina con la calculadora del sistema",
            CalcularRecargos => "Calculó actualización y recargos",
            DescargaDelSat => "Usó la descarga masiva del SAT",
            AmarrarOperaciones => "Amarró la factura con su pago",
            ConsultarLeyes => "Consultó la ley",
            ConsultarSentencias => "Consultó sentencias",
            ConciliarMes => "Concilió el banco",
            BuscarOperaciones => "Buscó en las operaciones",
            ExplicarOperacion => "Revisó el porqué de una operación",
            PolizasDelMes => "Consultó las pólizas",
            ImpuestosDelMes => "Consultó los impuestos",
            ProveedoresDelCliente => "Revisó a los proveedores",
            ClientesDelNegocio => "Revisó a los clientes y la cobranza",
            BancosDelNegocio => "Revisó el dinero en bancos",
            InventariosDelNegocio => "Revisó el inventario",
            RiesgosDelNegocio => "Revisó el mapa de riesgos",
            PermisosDelNegocio => "Revisó los permisos",
            GuardarPermiso => "Guardó el permiso en tu calendario",
            MarcarGobierno => "Guardó si el cliente es gobierno",
            RentasDelNegocio => "Revisó las rentas",
            ResultadosDelNegocio => "Revisó el estado de resultados",
            FlujosDelNegocio => "Revisó el flujo de efectivo",
            CapitalDelNegocio => "Revisó los cambios en el capital",
            NotasDelNegocio => "Revisó las notas a los estados financieros",
            DeclararRentas => "Guardó lo que dijiste de tus rentas",
            CompletarNota => "Completó un punto de las notas",
            AnotarDelNegocio => "Anotó en «Mi negocio» lo que contaste",
            ActividadesDelNegocio => "Revisó el estado de actividades",
            DeclararRestricciones => "Guardó las restricciones del patrimonio",
            LeyesQueLeAplican => "Revisó las leyes que te aplican",
            BuscarEnMisLeyes => "Revisó las leyes que subiste",
            PasarAMisLeyes => "Pasó la ley a «Mis leyes»",
            EncuadrarPregunta => "Encuadró la pregunta con tu perfil",
            BuscarClaveSat => "Buscó la clave SAT",
            RevisarClaves => "Revisó las claves de la factura",
            AnalizarOperacion => "Analizó la operación con la ley",
            TarifaIsr => "Consultó la tarifa de ISR",
            ActividadEnElSat => "Revisó cómo clasifica el SAT la actividad",
            ComercioExterior => "Consultó el comercio exterior de México",
            RelacionesEntreLeyes => "Revisó los artículos relacionados",
            LeerLey => "Leyó la ley",
            Solicitar => "Dejó una solicitud",
            VerSolicitudes or SolicitudesPendientes => "Revisó las solicitudes",
            ResolverSolicitud when uso.Entrada.ValueKind == JsonValueKind.Object && uso.Entrada.TryGetProperty("estado", out var es) =>
                es.GetString() == "rechazada" ? "Rechazó una solicitud" : "Marcó una solicitud como atendida",
            _ => null,
        };
    }

    /// <summary>
    /// La conversación de toda la cartera (solo equipo): sus herramientas (resumen, alta, bandeja) y TODAS las de un
    /// cliente, cada una con «cliente» para decir sobre cuál. El equipo trabaja ahí cualquier expediente sin elegirlo
    /// antes; los permisos los vuelve a exigir cada servicio con quien escribe.
    /// </summary>
    public static IReadOnlyList<HerramientaDelModelo> DeCartera(bool puedeInvitar = false)
    {
        var lista = new List<HerramientaDelModelo>
        {
            new(ResumenDeCartera,
                "Resumen de TODOS los clientes del despacho para un mes: semáforo (al día, atención, urgente), RFC, perfil completo en %, " +
                "documentos, facturas y estados de cuenta recibidos en el mes y la lista de pendientes de cada uno, con el id de cada cliente.",
                """{"type":"object","properties":{"anio":{"type":"integer","minimum":2000,"maximum":2100},"mes":{"type":"integer","minimum":1,"maximum":12}},"required":["anio","mes"]}"""),
            new(CrearCliente,
                "Da de alta un cliente nuevo del despacho (una organización: 1 cliente = 1 RFC). Úsala SOLO después de que la persona " +
                "confirme el nombre exacto que le propusiste. Después ya lo puedes trabajar aquí (perfil, invitar a su " +
                "gente) pasando «cliente». Si ya existe uno con ese nombre, devuelve error.",
                """{"type":"object","properties":{"nombre":{"type":"string","minLength":2,"maxLength":128},"descripcion":{"type":"string","maxLength":256}},"required":["nombre"]}"""),
            new(SolicitudesPendientes,
                "La bandeja del despacho: lo que los clientes han pedido (cambios, correcciones, aclaraciones) y sigue pendiente, " +
                "de toda la cartera, lo más viejo primero, con el nombre del cliente. Para atender una, resolver_solicitud con «cliente».",
                """{"type":"object","properties":{}}"""),
        };
        foreach (var h in Disponibles(puedeEditar: true, puedeInvitar, esEquipo: true))
        {
            lista.Add(SoloConsultaAlMotor(h.Nombre) ? h : ConCliente(h, obligatorio: !EnAmbas(h.Nombre)));
        }

        return lista;
    }

    private static HerramientaDelModelo ConCliente(HerramientaDelModelo h, bool obligatorio)
    {
        var esquema = JsonNode.Parse(h.JsonSchema)!.AsObject();
        if (esquema["properties"] is not JsonObject propiedades)
        {
            propiedades = new JsonObject();
            esquema["properties"] = propiedades;
        }

        propiedades["cliente"] = new JsonObject
        {
            ["type"] = "string",
            ["minLength"] = 2,
            ["maxLength"] = 128,
            ["description"] = "El cliente sobre el que trabajas: su id o su nombre como sale en resumen_de_cartera.",
        };
        if (obligatorio)
        {
            if (esquema["required"] is not JsonArray requeridos)
            {
                requeridos = new JsonArray();
                esquema["required"] = requeridos;
            }

            requeridos.Add("cliente");
        }

        var aviso = obligatorio ? " En la cartera, «cliente» dice de cuál." : " En la cartera, «cliente» si es para uno en particular.";
        return h with { Descripcion = h.Descripcion + aviso, JsonSchema = esquema.ToJsonString() };
    }

    /// <summary>Las que solo consultan al motor (sin base ni cliente): sirven en las dos conversaciones y pueden correr a la vez.</summary>
    /// <summary>Las de claves SAT: en la cartera van sin la constancia de un cliente.</summary>
    /// <remarks>Las leyes de un lugar también: sin cliente, con el estado y el municipio que dijeron.</remarks>
    public static bool EnAmbas(string nombre) => nombre is BuscarClaveSat or RevisarClaves or LeyesQueLeAplican or AnalizarOperacion;

    /// <remarks>Armar un archivo tampoco toca la base ni a un cliente: va con ellas.</remarks>
    public static bool SoloConsultaAlMotor(string nombre) => nombre is ConsultarLeyes or ConsultarSentencias or TarifaIsr or ActividadEnElSat or ComercioExterior or RelacionesEntreLeyes or LeerLey or GenerarArchivo or ImpuestosEstatales or ProyectarNomina or CalcularRecargos;

    /// <summary>Formato, nombre y contenido de un archivo que pidió armar el asistente, con su cálculo y su documento formal.</summary>
    public static ArchivoPedidoAlAsistente ArchivoPedido(JsonElement entrada)
    {
        var formato = AuxiliarContable.Exportaciones.ArchivoDesdeTexto.Formato(Opcional(entrada, "formato"))
                      ?? throw new UserFriendlyException("«formato» va como excel, pdf, word, powerpoint o csv.");
        var contenido = Texto(entrada, "contenido");
        if (contenido.Trim().Length < 2)
        {
            throw new UserFriendlyException("Falta «contenido»: lo que debe llevar el archivo.");
        }

        return new ArchivoPedidoAlAsistente(formato, Opcional(entrada, "nombre"), contenido,
            formato == AuxiliarContable.Exportaciones.FormatoDeArchivo.Excel ? AuxiliarContable.Exportaciones.CalculoDeArchivo.Leer(entrada) : null,
            formato is AuxiliarContable.Exportaciones.FormatoDeArchivo.Pdf or AuxiliarContable.Exportaciones.FormatoDeArchivo.Word ? Opcional(entrada, "formal") : null);
    }

    private async Task<string> RecargosAsync(JsonElement entrada)
    {
        var adeudos = new List<AdeudoParaElMotor>();
        foreach (var a in entrada.ValueKind == JsonValueKind.Object && entrada.TryGetProperty("adeudos", out var l) && l.ValueKind == JsonValueKind.Array
                     ? l.EnumerateArray().Take(50) : [])
        {
            var limite = Opcional(a, "fecha_limite");
            if (limite is null || !DateTime.TryParse(limite, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var fl))
            {
                throw new UserFriendlyException("Cada adeudo lleva «fecha_limite» como AAAA-MM-DD (el día en que debió pagarse).");
            }

            adeudos.Add(new AdeudoParaElMotor(Opcional(a, "concepto") ?? $"Adeudo {adeudos.Count + 1}", Decimal(a, "importe") ?? throw new UserFriendlyException("Cada adeudo lleva su «importe»."), fl.Date));
        }

        if (adeudos.Count == 0)
        {
            throw new UserFriendlyException("Pasa al menos un adeudo: concepto, importe y fecha_limite.");
        }

        DateTime? pago = Opcional(entrada, "fecha_pago") is { } fp
            && DateTime.TryParse(fp, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d)
            ? d.Date : null;
        var r = await _motor.AccesoriosAsync(adeudos, pago);
        return JsonSerializer.Serialize(new
        {
            fechaDePago = r.Pago,
            tasaMensualDeRecargos = r.Tasa,
            adeudos = r.Adeudos.Select(x => new
            {
                concepto = x.Clave, x.Importe, fechaLimite = x.Limite, x.Meses, factorDeActualizacion = x.Factor,
                x.Actualizacion, x.Recargos, x.Total, x.Fundamento, aviso = string.IsNullOrWhiteSpace(x.Aviso) ? null : x.Aviso,
            }),
            total = r.Adeudos.Sum(x => x.Total),
            nota = "Las multas (arts. 81-82 CFF) van aparte; si paga antes de que el SAT lo requiera, por omitir la declaración no hay multa (art. 73 CFF).",
        }, Json);
    }

    private async Task<string> ProyeccionDeNominaAsync(JsonElement entrada)
    {
        var pedido = JsonNode.Parse(entrada.GetRawText())!.AsObject();
        var porMes = pedido["por_mes"]?.GetValueKind() == JsonValueKind.True;
        pedido.Remove("por_mes");
        string json;
        try
        {
            json = await _motor.ProyectarNominaAsync(pedido.ToJsonString());
        }
        catch (MotorFiscalNoDisponibleException ex) when (ex.Data["Codigo"] is 422)
        {
            throw new UserFriendlyException("Datos de la plantilla no válidos: " + (ex.Data["Detalle"] as string ?? "revisa salario y cuántos."));
        }

        // Mes por mes solo si lo pidieron: son doce renglones que cuestan tokens en cada vuelta.
        var nodo = JsonNode.Parse(json)!.AsObject();
        if (!porMes)
        {
            nodo.Remove("meses");
        }

        return nodo.ToJsonString(Json);
    }

    private async Task<string> EstatalesAsync(JsonElement entrada)
    {
        var estado = Texto(entrada, "estado").Trim();
        var anio = Entero(entrada, "anio");
        string json;
        try
        {
            json = await _motor.ImpuestosEstatalesAsync(estado, anio);
        }
        catch (MotorFiscalNoDisponibleException ex) when (ex.Data["Codigo"] is 404)
        {
            throw new UserFriendlyException($"No reconozco el estado «{estado}». Usa su nombre, p. ej. «Morelos» o «Ciudad de México».");
        }

        var nodo = JsonNode.Parse(json)!.AsObject();
        // Día de pago y recargos: de la tabla del sistema (leyes de hacienda e ingresos de cada año, con su cita).
        if (AuxiliarContable.Concentrado.IsnPorEstado.Buscar(nodo["nombre"]?.GetValue<string>() ?? estado, anio) is { } regla)
        {
            nodo["pago_y_recargos"] = JsonSerializer.SerializeToNode(new
            {
                diaDePagoDelMesSiguiente = regla.Dia,
                fundamentoDelPlazo = regla.FundamentoPlazo,
                tasaDeRecargosMensual = regla.Tasa,
                fundamentoDeRecargos = regla.FundamentoRecargos,
                ejercicio = regla.Ejercicio,
                heredadoDe = regla.HeredadoDe,
            }, Json);
        }

        return Recortado(nodo.ToJsonString(Json));
    }

    /// <summary>
    /// El archivo que pidió el asistente. Si lleva el papel de trabajo de la nómina, el motor vuelve a proyectar la plantilla
    /// (sin IA, siempre igual) y con eso se arman sus hojas con fórmulas.
    /// </summary>
    public async Task<AuxiliarContable.Exportaciones.ArchivoGenerado> GenerarArchivoAsync(JsonElement entrada)
    {
        var pedido = ArchivoPedido(entrada);
        if (pedido.Calculo?.Nomina is { } nomina)
        {
            var e = JsonNode.Parse(nomina.EntradaJson)!.AsObject();
            e.Remove("por_mes");
            e.Remove("mes_por_mes");
            string json;
            try
            {
                json = await _motor.ProyectarNominaAsync(e.ToJsonString());
            }
            catch (MotorFiscalNoDisponibleException ex) when (ex.Data["Codigo"] is 422)
            {
                throw new UserFriendlyException("La entrada de «calculo.nomina» no es válida: " + (ex.Data["Detalle"] as string ?? "revisa salario y cuántos."));
            }

            pedido = pedido with { Calculo = pedido.Calculo.ConNomina(json) };
        }

        return pedido.Generar();
    }

    /// <summary>Los proveedores del cliente o la ficha de uno (de «Mi negocio»), recortados: cada carácter cuesta tokens.</summary>
    private async Task<string> ProveedoresAsync(Guid organizacionId, JsonElement entrada)
    {
        var hoy = DateTime.Today;
        var anio = Entero(entrada, "anio") ?? hoy.Year;
        var mes = Entero(entrada, "mes") ?? (anio == hoy.Year ? hoy.Month : 12);
        if (entrada.ValueKind == JsonValueKind.Object && entrada.TryGetProperty("productos", out var pr) && pr.ValueKind == JsonValueKind.True)
        {
            var precios = await _negocio.GetPreciosAsync(organizacionId, anio, mes, Opcional(entrada, "rfc"));
            var mas = Math.Max(0, precios.Productos.Count - 25);
            precios.Productos = precios.Productos.Take(25).ToList();
            return JsonSerializer.Serialize(new { precios, productosQueNoSeMuestran = mas }, Json);
        }

        if (Opcional(entrada, "rfc") is { Length: > 0 } rfc)
        {
            var f = await _negocio.GetProveedorAsync(organizacionId, anio, mes, rfc);
            f.Operaciones = f.Operaciones.Take(25).ToList();
            return JsonSerializer.Serialize(f, Json);
        }

        var p = await _negocio.GetProveedoresAsync(organizacionId, anio, mes);
        return JsonSerializer.Serialize(new
        {
            p.Anio, p.Mes, p.HayContabilidad, p.ComprasDelAnio, p.SaldoTotal, p.Dependencia, p.PosiblesDuplicados, p.Recurrentes, p.Lista69B, p.Avisos,
            Proveedores = p.Proveedores.Take(40), Mas = Math.Max(0, p.Proveedores.Count - 40),
        }, Json);
    }

    /// <summary>Los clientes del negocio o la ficha de uno; con «productos», lo que vende y a qué precio.</summary>
    private async Task<string> ClientesDelNegocioAsync(Guid organizacionId, JsonElement entrada)
    {
        var hoy = DateTime.Today;
        var anio = Entero(entrada, "anio") ?? hoy.Year;
        var mes = Entero(entrada, "mes") ?? (anio == hoy.Year ? hoy.Month : 12);
        if (entrada.ValueKind == JsonValueKind.Object && entrada.TryGetProperty("productos", out var pr) && pr.ValueKind == JsonValueKind.True)
        {
            var precios = await _negocio.GetPreciosAsync(organizacionId, anio, mes, Opcional(entrada, "rfc"), "ventas");
            var mas = Math.Max(0, precios.Productos.Count - 25);
            precios.Productos = precios.Productos.Take(25).ToList();
            return JsonSerializer.Serialize(new { precios, productosQueNoSeMuestran = mas }, Json);
        }

        if (Opcional(entrada, "rfc") is { Length: > 0 } rfc)
        {
            var f = await _negocio.GetClienteAsync(organizacionId, anio, mes, rfc);
            f.Operaciones = f.Operaciones.Take(25).ToList();
            return JsonSerializer.Serialize(f, Json);
        }

        var c = await _negocio.GetClientesAsync(organizacionId, anio, mes);
        return JsonSerializer.Serialize(new
        {
            c.Anio, c.Mes, c.HayContabilidad, c.VentasDelAnio, c.SaldoTotal, c.Vencido, c.Dependencia, c.VentasReales, c.Gobierno, c.Avisos,
            Clientes = c.Clientes.Take(40), Mas = Math.Max(0, c.Clientes.Count - 40),
        }, Json);
    }

    private async Task<string> BancosDelNegocioAsync(Guid organizacionId, JsonElement entrada)
    {
        var hoy = DateTime.Today;
        var anio = Entero(entrada, "anio") ?? hoy.Year;
        var mes = Entero(entrada, "mes") ?? (anio == hoy.Year ? hoy.Month : 12);
        var b = await _negocio.GetBancosAsync(organizacionId, anio, mes);
        b.SinFactura = b.SinFactura.Take(20).ToList();
        return JsonSerializer.Serialize(b, Json);
    }

    private async Task<string> GuardarPermisoAsync(Guid organizacionId, JsonElement entrada)
    {
        static DateOnly? Fecha(string? s) => DateOnly.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, out var f) ? f : null;
        var p = await _permisos.GuardarRegistroAsync(organizacionId, new AuxiliarContable.Permisos.GuardarRegistroDePermisoDto
        {
            Clave = Texto(entrada, "clave"), Nombre = Opcional(entrada, "nombre"), Folio = Opcional(entrada, "folio"),
            Emitido = Fecha(Opcional(entrada, "emitido")), Vence = Fecha(Opcional(entrada, "vence")), Nota = Opcional(entrada, "nota"),
            Atendida = entrada.TryGetProperty("atendida", out var at) && at.ValueKind == JsonValueKind.True,
        });
        return JsonSerializer.Serialize(new { guardado = true, p.Registros, p.SinRegistro, nota = "Dile en una frase qué quedó y cuándo le avisaremos." }, Json);
    }

    private async Task<string> RiesgosDelNegocioAsync(Guid organizacionId, JsonElement entrada)
    {
        var hoy = DateTime.Today;
        var anio = Entero(entrada, "anio") ?? hoy.Year;
        var mes = Entero(entrada, "mes") ?? (anio == hoy.Year ? hoy.Month : 12);
        return JsonSerializer.Serialize(await _negocio.GetRiesgosAsync(organizacionId, anio, mes), Json);
    }

    private async Task<string> InventariosDelNegocioAsync(Guid organizacionId, JsonElement entrada)
    {
        var hoy = DateTime.Today;
        var anio = Entero(entrada, "anio") ?? hoy.Year;
        var mes = Entero(entrada, "mes") ?? (anio == hoy.Year ? hoy.Month : 12);
        var i = await _negocio.GetInventariosAsync(organizacionId, anio, mes);
        i.Productos = i.Productos.Take(40).ToList();
        return JsonSerializer.Serialize(i, Json);
    }

    private async Task<string> ResultadosDelNegocioAsync(Guid organizacionId, JsonElement entrada)
    {
        var hoy = DateTime.Today;
        var anio = Entero(entrada, "anio") ?? hoy.Year;
        var mes = Entero(entrada, "mes") ?? (anio == hoy.Year ? hoy.Month : 12);
        var r = await _negocio.GetResultadosAsync(organizacionId, anio, mes);
        r.Fichas = [];                                 // el modelo consulta la NIF por su cuenta
        return JsonSerializer.Serialize(r, Json);
    }

    private async Task<string> FlujosDelNegocioAsync(Guid organizacionId, JsonElement entrada)
    {
        var hoy = DateTime.Today;
        var anio = Entero(entrada, "anio") ?? hoy.Year;
        var mes = Entero(entrada, "mes") ?? (anio == hoy.Year ? hoy.Month : 12);
        var f = await _negocio.GetFlujosAsync(organizacionId, anio, mes);
        f.Fichas = [];
        foreach (var c in f.Actividades.SelectMany(a => a.Conceptos))
        {
            c.Polizas = c.Polizas.Take(5).ToList();
        }

        return JsonSerializer.Serialize(f, Json);
    }

    private async Task<string> CapitalDelNegocioAsync(Guid organizacionId, JsonElement entrada)
    {
        var hoy = DateTime.Today;
        var anio = Entero(entrada, "anio") ?? hoy.Year;
        var mes = Entero(entrada, "mes") ?? (anio == hoy.Year ? hoy.Month : 12);
        var c = await _negocio.GetCapitalAsync(organizacionId, anio, mes);
        c.Fichas = [];
        foreach (var r in c.Renglones)
        {
            r.Polizas = r.Polizas.Take(5).ToList();
        }

        return JsonSerializer.Serialize(c, Json);
    }

    private async Task<string> NotasDelNegocioAsync(Guid organizacionId, JsonElement entrada)
    {
        var hoy = DateTime.Today;
        var anio = Entero(entrada, "anio") ?? hoy.Year;
        var mes = Entero(entrada, "mes") ?? (anio == hoy.Year ? hoy.Month : 12);
        return JsonSerializer.Serialize(await _negocio.GetNotasAsync(organizacionId, anio, mes), Json);
    }

    private async Task<string> ActividadesDelNegocioAsync(Guid organizacionId, JsonElement entrada)
    {
        var hoy = DateTime.Today;
        var anio = Entero(entrada, "anio") ?? hoy.Year;
        var mes = Entero(entrada, "mes") ?? (anio == hoy.Year ? hoy.Month : 12);
        var a = await _negocio.GetActividadesAsync(organizacionId, anio, mes);
        a.Fichas = [];
        foreach (var r in a.Secciones.SelectMany(s => s.Renglones))
        {
            r.Polizas = r.Polizas.Take(5).ToList();
        }

        return JsonSerializer.Serialize(a, Json);
    }

    private async Task<string> DeclararRestriccionesAsync(Guid organizacionId, JsonElement entrada)
    {
        var d = (await _negocio.GetActividadesAsync(organizacionId, DateTime.Today.Year, DateTime.Today.Month)).Restricciones;
        void Agregar(List<string> lista, string? c)
        {
            if (c is not null && !lista.Contains(c))
            {
                lista.Add(c);
            }
        }

        if (Opcional(entrada, "quitar") is { } quitar)
        {
            d.Temporales.Remove(quitar);
            d.Permanentes.Remove(quitar);
            d.DeProgramas.Remove(quitar);
        }

        Agregar(d.Temporales, Opcional(entrada, "agregar_temporal"));
        Agregar(d.Permanentes, Opcional(entrada, "agregar_permanente"));
        Agregar(d.DeProgramas, Opcional(entrada, "agregar_programa"));
        if (Opcional(entrada, "nota") is { } nota)
        {
            d.Nota = nota;
        }

        var guardada = await _negocio.GuardarRestriccionesAsync(organizacionId, d);
        return JsonSerializer.Serialize(new { guardado = true, restricciones = guardada, nota = "Dile en una frase qué quedó y que lo puede cambiar en Estados financieros › Actividades." }, Json);
    }

    /// <summary>Agrega (o reemplaza) lo que el cliente cuenta de su negocio; pasa por el mismo servicio y permisos que la pantalla.</summary>
    private async Task<string> AnotarDelNegocioAsync(Guid organizacionId, JsonElement entrada)
    {
        var servicio = _acercaDelServicio;
        var reemplazar = Opcional(entrada, "reemplazar")?.Trim();
        var agregar = Opcional(entrada, "agregar")?.Trim();
        if (string.IsNullOrEmpty(reemplazar) && string.IsNullOrEmpty(agregar))
        {
            throw new UserFriendlyException("Falta «agregar» o «reemplazar».");
        }

        string texto;
        if (!string.IsNullOrEmpty(reemplazar))
        {
            texto = reemplazar;
        }
        else
        {
            var actual = (await servicio.GetAsync(organizacionId)).Texto.Trim();
            texto = actual.Length == 0 ? agregar! : actual + "\n" + agregar;
        }

        var guardado = await servicio.GuardarAsync(organizacionId, new MiNegocio.GuardarAcercaDelNegocioDto { Texto = texto });
        return JsonSerializer.Serialize(new
        {
            guardado = true,
            texto = guardado.Texto,
            nota = "Dile en una frase qué anotaste y que lo puede ver o cambiar en «Mi negocio».",
        }, Json);
    }

    private async Task<string> CompletarNotaAsync(Guid organizacionId, JsonElement entrada)
    {
        var anio = Entero(entrada, "anio") ?? DateTime.Today.Year;
        var guardado = await _negocio.GuardarTextoDeNotaAsync(organizacionId,
            new MiNegocio.TextoDeNotaDto { Anio = anio, Clave = Opcional(entrada, "clave") ?? "", Texto = Opcional(entrada, "texto") });
        return JsonSerializer.Serialize(new
        {
            guardado = guardado.Texto is not null, borrado = guardado.Texto is null, anio, punto = guardado,
            nota = "Dile en una frase qué quedó en la nota y que lo puede revisar en Estados financieros › Notas.",
        }, Json);
    }

    private async Task<string> RentasDelNegocioAsync(Guid organizacionId, JsonElement entrada)
    {
        var hoy = DateTime.Today;
        var anio = Entero(entrada, "anio") ?? hoy.Year;
        var mes = Entero(entrada, "mes") ?? (anio == hoy.Year ? hoy.Month : 12);
        var r = await _negocio.GetArrendamientosAsync(organizacionId, anio, mes);
        foreach (var a in r.Arrendadores)
        {
            a.Operaciones = a.Operaciones.Take(8).ToList();
        }

        return JsonSerializer.Serialize(r, Json);
    }

    /// <summary>Cambia solo lo que mandó el modelo sobre lo que ya estaba declarado, y lo guarda (valida el servicio).</summary>
    private async Task<string> DeclararRentasAsync(Guid organizacionId, JsonElement entrada)
    {
        var d = await _negocio.GetRentasDeclaradasAsync(organizacionId);
        if (entrada.ValueKind == JsonValueKind.Object && entrada.TryGetProperty("agregar_arrendador", out var a) && a.ValueKind == JsonValueKind.Object)
        {
            var rfc = (Opcional(a, "rfc") ?? "").Trim().ToUpperInvariant();
            var previo = d.Arrendadores.FirstOrDefault(x => x.Rfc == rfc);
            d.Arrendadores.RemoveAll(x => x.Rfc == rfc);
            var relacion = Opcional(a, "relacion");
            d.Arrendadores.Add(new MiNegocio.ArrendadorDeclaradoDto
            {
                Rfc = rfc, Nombre = Opcional(a, "nombre") ?? previo?.Nombre, Local = Opcional(a, "local") ?? previo?.Local,
                Relacion = relacion == null ? previo?.Relacion : relacion == "ninguna" ? null : relacion,
            });
        }

        if (Opcional(entrada, "quitar_arrendador") is { } quitar)
        {
            d.Arrendadores.RemoveAll(x => x.Rfc == quitar.Trim().ToUpperInvariant());
        }

        if (Opcional(entrada, "agregar_cuenta") is { } cuenta && !d.Cuentas.Contains(cuenta.Trim()))
        {
            d.Cuentas.Add(cuenta.Trim());
        }

        if (Opcional(entrada, "quitar_cuenta") is { } sinCuenta)
        {
            d.Cuentas.Remove(sinCuenta.Trim());
        }

        if (Opcional(entrada, "sin_renta") is { } motivo)
        {
            d.SinRenta = motivo == "ninguno" ? null : motivo;
        }

        if (Opcional(entrada, "nota") is { } nota)
        {
            d.Nota = nota;
        }

        var guardada = await _negocio.GuardarRentasAsync(organizacionId, d);
        return JsonSerializer.Serialize(new { guardado = true, declaracion = guardada, nota = "Dile en una frase qué quedó guardado y que lo puede cambiar en Mi negocio › Rentas." }, Json);
    }

    private async Task<string> ArmarArchivoAsync(JsonElement entrada)
    {
        var archivo = await GenerarArchivoAsync(entrada);
        return JsonSerializer.Serialize(new
        {
            listo = true,
            archivo = archivo.Nombre,
            // Lo que dio el Excel al calcularse: si no coincide con lo que dijiste, corrige la fórmula o tu respuesta.
            resultados = archivo.Resultados?.Select(r => new { r.Concepto, r.Valor }),
            nota = "El botón para descargarlo aparece debajo de tu respuesta. No pongas enlaces.",
        }, Json);
    }

    /// <summary>Los conceptos que dio el modelo (clave, unidad, descripción).</summary>
    private static List<ConceptoParaRevisar> ConceptosDe(JsonElement entrada) =>
        entrada.ValueKind == JsonValueKind.Object && entrada.TryGetProperty("conceptos", out var lista) && lista.ValueKind == JsonValueKind.Array
            ? lista.EnumerateArray().Where(c => c.ValueKind == JsonValueKind.Object)
                .Select(c => new ConceptoParaRevisar(Opcional(c, "clave") ?? "", Opcional(c, "unidad") ?? "", Opcional(c, "descripcion") ?? ""))
                .ToList()
            : [];

    /// <summary>Lo que vuelve del motor, con tope: cada carácter cuesta tokens en cada vuelta.</summary>
    private static string Recortado(string json) => json.Length > 12_000 ? json[..12_000] + " […]" : json;

    public async Task<BloqueDeResultadoDeHerramienta> EjecutarAsync(Guid organizacionId, BloqueDeUsoDeHerramienta uso)
    {
        // En la cartera, una herramienta de cliente se ejecuta sobre el que dice «cliente».
        if (organizacionId == Guid.Empty && !SoloConsultaAlMotor(uso.Nombre)
            && uso.Nombre is not (ResumenDeCartera or CrearCliente or SolicitudesPendientes))
        {
            var cliente = Opcional(uso.Entrada, "cliente");
            if (cliente is not null || !EnAmbas(uso.Nombre))
            {
                try
                {
                    return await EjecutarAsync(await ClienteDeLaCarteraAsync(cliente), uso);
                }
                catch (UserFriendlyException ex)
                {
                    return new BloqueDeResultadoDeHerramienta(uso.Id, ex.Message, EsError: true);
                }
            }
        }

        // El candado entre las dos clases de conversación: en la de la cartera (Guid.Empty) solo sus
        // herramientas (resumen y alta); en la de un cliente, nunca esas. Lo que pida el modelo no lo salta.
        if (!SoloConsultaAlMotor(uso.Nombre) && !EnAmbas(uso.Nombre) && (organizacionId == Guid.Empty) != (uso.Nombre is ResumenDeCartera or CrearCliente or SolicitudesPendientes))
        {
            return new BloqueDeResultadoDeHerramienta(uso.Id, $"La herramienta «{uso.Nombre}» no está disponible en esta conversación.", EsError: true);
        }

        try
        {
            var contenido = uso.Nombre switch
            {
                ConsultarLeyes => await LeyesAsync(uso.Entrada),
                ConsultarSentencias => await SentenciasAsync(uso.Entrada),
                ConciliarMes => await ConciliarAsync(organizacionId, uso.Entrada),
                BuscarOperaciones => await _consultas.BuscarOperacionesAsync(organizacionId, new ConsultasDelAsistente.FiltroDeOperaciones(
                    Opcional(uso.Entrada, "texto"), Entero(uso.Entrada, "anio"), Entero(uso.Entrada, "mes"),
                    Decimal(uso.Entrada, "importe_minimo"), Decimal(uso.Entrada, "importe_maximo"),
                    Opcional(uso.Entrada, "sentido"), Opcional(uso.Entrada, "falta"), Lista(uso.Entrada, "terminos"))),
                EncuadrarPregunta => await _consultas.EncuadrarPreguntaAsync(organizacionId, Texto(uso.Entrada, "pregunta")),
                BuscarClaveSat => Recortado(organizacionId == Guid.Empty
                    ? await _claves.BuscarSinClienteAsync(Texto(uso.Entrada, "descripcion"))
                    : await _claves.BuscarAsync(organizacionId, Texto(uso.Entrada, "descripcion"))),
                RevisarClaves => Recortado(Opcional(uso.Entrada, "uuid") is { Length: > 0 } uuid
                    ? organizacionId == Guid.Empty
                        ? throw new UserFriendlyException("Para revisar una factura por su folio fiscal, di de qué cliente es («cliente»).")
                        : await _claves.RevisarFacturaAsync(organizacionId, uuid)
                    : organizacionId == Guid.Empty
                        ? await _claves.RevisarSinClienteAsync(ConceptosDe(uso.Entrada))
                        : await _claves.RevisarAsync(organizacionId, ConceptosDe(uso.Entrada))),
                ExplicarOperacion => await _consultas.ExplicarOperacionAsync(organizacionId,
                    Opcional(uso.Entrada, "operacionId") != null ? Id(uso.Entrada, "operacionId") : (Guid?)null,
                    Opcional(uso.Entrada, "uuid")),
                PolizasDelMes => await _consultas.PolizasDelMesAsync(organizacionId,
                    Entero(uso.Entrada, "anio") ?? throw new UserFriendlyException("Falta «anio»."),
                    Entero(uso.Entrada, "mes") ?? throw new UserFriendlyException("Falta «mes»."),
                    Opcional(uso.Entrada, "texto")),
                ImpuestosDelMes => await _consultas.ImpuestosDelMesAsync(organizacionId,
                    Entero(uso.Entrada, "anio") ?? throw new UserFriendlyException("Falta «anio»."),
                    Entero(uso.Entrada, "mes") ?? throw new UserFriendlyException("Falta «mes».")),
                LeyesQueLeAplican => await _consultas.LeyesQueLeAplicanAsync(organizacionId, Opcional(uso.Entrada, "tema"),
                    Opcional(uso.Entrada, "estado"), Opcional(uso.Entrada, "municipio")),
                BuscarEnMisLeyes => await _consultas.BuscarEnMisLeyesAsync(organizacionId, Texto(uso.Entrada, "texto")),
                PasarAMisLeyes => await _consultas.PasarAMisLeyesAsync(organizacionId, Texto(uso.Entrada, "archivo"), Texto(uso.Entrada, "ambito"),
                    Opcional(uso.Entrada, "estado"), Opcional(uso.Entrada, "municipio"), Opcional(uso.Entrada, "materia")),
                Solicitar => SolicitudesJson([await _solicitudes.CrearAsync(organizacionId, new CrearSolicitudDto
                {
                    Tipo = Texto(uso.Entrada, "tipo") switch
                    {
                        "cambio" => TipoDeSolicitud.Cambio,
                        "documento" => TipoDeSolicitud.Documento,
                        "aclaracion" => TipoDeSolicitud.Aclaracion,
                        var t => throw new UserFriendlyException($"Tipo desconocido: «{t}». Usa cambio, documento o aclaracion."),
                    },
                    Texto = Texto(uso.Entrada, "texto"),
                    OperacionId = Opcional(uso.Entrada, "operacionId") != null ? Id(uso.Entrada, "operacionId") : (Guid?)null,
                })]),
                VerSolicitudes => SolicitudesJson(await _solicitudes.GetListAsync(organizacionId,
                    uso.Entrada.ValueKind == JsonValueKind.Object && uso.Entrada.TryGetProperty("solo_pendientes", out var sp)
                    && sp.ValueKind == JsonValueKind.True)),
                ResolverSolicitud => SolicitudesJson([await _solicitudes.ResolverAsync(organizacionId, Id(uso.Entrada, "solicitudId"),
                    new ResolverSolicitudDto
                    {
                        Estado = Texto(uso.Entrada, "estado") == "rechazada" ? EstadoDeSolicitud.Rechazada : EstadoDeSolicitud.Atendida,
                        Respuesta = Opcional(uso.Entrada, "respuesta"),
                    })]),
                SolicitudesPendientes => SolicitudesJson(await _solicitudes.GetPendientesDelDespachoAsync()),
                GenerarArchivo => await ArmarArchivoAsync(uso.Entrada),
                ProveedoresDelCliente => await ProveedoresAsync(organizacionId, uso.Entrada),
                ClientesDelNegocio => await ClientesDelNegocioAsync(organizacionId, uso.Entrada),
                BancosDelNegocio => await BancosDelNegocioAsync(organizacionId, uso.Entrada),
                InventariosDelNegocio => await InventariosDelNegocioAsync(organizacionId, uso.Entrada),
                RiesgosDelNegocio => await RiesgosDelNegocioAsync(organizacionId, uso.Entrada),
                GuardarPermiso => await GuardarPermisoAsync(organizacionId, uso.Entrada),
                MarcarGobierno => JsonSerializer.Serialize((await _negocio.MarcarGobiernoAsync(organizacionId, DateTime.Today.Year, DateTime.Today.Month,
                    new AuxiliarContable.MiNegocio.MarcarGobiernoDto { Rfc = Texto(uso.Entrada, "rfc"), Nivel = Opcional(uso.Entrada, "nivel") })).Gobierno, Json),
                PermisosDelNegocio => JsonSerializer.Serialize(await _permisos.GetAsync(organizacionId, Opcional(uso.Entrada, "giro"), Opcional(uso.Entrada, "municipio")) is var pd
                    ? new { pd.Cubierto, pd.Nota, pd.Municipio, pd.MunicipioDelDomicilio, pd.Giro, pd.GiroNombre, pd.Actividad, pd.Uma, pd.Municipales, pd.Estatales,
                            pd.Registros, pd.SinRegistro, pd.CompraAlcohol, pd.TieneLicenciaDeAlcohol,
                            pd.AperturaSinAlcoholUma, pd.AperturaConAlcoholUma, pd.ImpactoAmbiental, pd.TemasAparte, pd.Fuente,
                            giros = pd.Giros.Select(g => g.Clave + " " + g.Nombre) }
                    : null, Json),
                RentasDelNegocio => await RentasDelNegocioAsync(organizacionId, uso.Entrada),
                ResultadosDelNegocio => await ResultadosDelNegocioAsync(organizacionId, uso.Entrada),
                FlujosDelNegocio => await FlujosDelNegocioAsync(organizacionId, uso.Entrada),
                CapitalDelNegocio => await CapitalDelNegocioAsync(organizacionId, uso.Entrada),
                NotasDelNegocio => await NotasDelNegocioAsync(organizacionId, uso.Entrada),
                DeclararRentas => await DeclararRentasAsync(organizacionId, uso.Entrada),
                CompletarNota => await CompletarNotaAsync(organizacionId, uso.Entrada),
                AnotarDelNegocio => await AnotarDelNegocioAsync(organizacionId, uso.Entrada),
                ActividadesDelNegocio => await ActividadesDelNegocioAsync(organizacionId, uso.Entrada),
                DeclararRestricciones => await DeclararRestriccionesAsync(organizacionId, uso.Entrada),
                ImpuestosEstatales => await EstatalesAsync(uso.Entrada),
                ProyectarNomina => await ProyeccionDeNominaAsync(uso.Entrada),
                CalcularRecargos => await RecargosAsync(uso.Entrada),
                DescargaDelSat => await DescargaDelSatAsync(organizacionId, uso.Entrada),
                AmarrarOperaciones => await AmarrarAsync(organizacionId, uso.Entrada),
                LeerLey => await _motor.LeerLeyAsync(Texto(uso.Entrada, "clave"), Entero(uso.Entrada, "desde") ?? 0, 3,
                    Opcional(uso.Entrada, "articulo")),
                ActividadEnElSat => await _motor.ActividadEnElSimuladorAsync(Texto(uso.Entrada, "actividad")),
                ComercioExterior => await _motor.ComercioExteriorAsync(Opcional(uso.Entrada, "fraccion"), Opcional(uso.Entrada, "mercancia")),
                RelacionesEntreLeyes => await _motor.RelacionesEntreLeyesAsync(Opcional(uso.Entrada, "tema"), Opcional(uso.Entrada, "ley"),
                    Opcional(uso.Entrada, "articulo"), Entero(uso.Entrada, "anio")),
                TarifaIsr => await _motor.TarifaIsrAsync(
                    Texto(uso.Entrada, "periodo") switch
                    {
                        "diario" => 1,
                        "semanal" => 7,
                        "decenal" => 10,
                        "catorcenal" => 14,
                        "quincenal" => 15,
                        "mensual" => 30,
                        var p => throw new UserFriendlyException($"Periodo desconocido: «{p}»."),
                    },
                    Decimal(uso.Entrada, "base"), Entero(uso.Entrada, "mes")),
                AnalizarOperacion => await _consultas.AnalizarOperacionAsync(organizacionId, Texto(uso.Entrada, "descripcion"),
                    Opcional(uso.Entrada, "fecha") is { } f
                        ? DateTime.TryParse(f, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var d)
                            ? d.Date
                            : throw new UserFriendlyException("«fecha» va como AAAA-MM-DD.")
                        : null,
                    Opcional(uso.Entrada, "contraparte_tipo"), Opcional(uso.Entrada, "contraparte_residencia"),
                    Lista(uso.Entrada, "disparadores"),
                    uso.Entrada.ValueKind == JsonValueKind.Object && uso.Entrada.TryGetProperty("supuesto", out var sup)
                        && sup.ValueKind == JsonValueKind.Object ? sup : null),
                ResumenDeCartera => await CarteraAsync(uso.Entrada),
                CrearCliente => await CrearClienteAsync(uso.Entrada),
                InvitarPersona => await InvitarAsync(organizacionId, uso.Entrada),
                ConsultarPerfil => Perfil(await _perfiles.GetAsync(organizacionId),
                    await MiNegocio.MemoriaDelNegocio.TextoAsync(_acercaDelNegocio, _loQueCuenta, organizacionId, _identificador)),
                ResumenDeDocumentos => await ResumenAsync(organizacionId),
                BuscarDocumentos => await BuscarAsync(organizacionId, uso.Entrada),
                GuardarDato => await GuardarAsync(organizacionId, uso.Entrada),
                ConfirmarDato => await ConfirmarAsync(organizacionId, uso.Entrada),
                PersonasDelCliente => Personas(await _organizaciones.GetAsync(organizacionId)),
                CambiarPapel => Personas(await _organizaciones.CambiarRolDeMiembroAsync(organizacionId, Id(uso.Entrada, "userId"),
                    new CambiarRolEnOrganizacionDto { Rol = Papel(Texto(uso.Entrada, "papel")) })),
                QuitarPersona => Personas(await _organizaciones.QuitarMiembroAsync(organizacionId, Id(uso.Entrada, "userId"))),
                _ => throw new UserFriendlyException($"No existe la herramienta «{uso.Nombre}»."),
            };
            return new BloqueDeResultadoDeHerramienta(uso.Id, contenido);
        }
        catch (UserFriendlyException ex)
        {
            return new BloqueDeResultadoDeHerramienta(uso.Id, ex.Message, EsError: true);
        }
        catch (MotorFiscalNoDisponibleException)
        {
            // Sin detalles técnicos: el modelo solo tiene que decir que ahora no pudo consultar.
            return new BloqueDeResultadoDeHerramienta(uso.Id,
                uso.Nombre switch
                {
                    ConsultarSentencias => "La librería de sentencias no está disponible en este momento. Dilo así y no cites tesis de memoria.",
                    ConciliarMes => "El motor fiscal no responde en este momento: no se pudo conciliar. Dilo así.",
                    TarifaIsr => "La tarifa de ISR no está disponible en este momento. Dilo así y no la escribas de memoria.",
                    ActividadEnElSat => "La clasificación del SAT no está disponible en este momento. Dilo así y apóyate solo en la ley.",
                    AnalizarOperacion => "El análisis de la operación no respondió a tiempo. Sigue sin él: consulta las leyes (consultar_leyes) y contesta con lo que encuentres.",
                    ComercioExterior => "Las cifras de comercio exterior no están disponibles en este momento. Dilo así, no des cifras de memoria y sugiere DataMéxico.",
                    RelacionesEntreLeyes => "El índice de artículos relacionados no respondió. Sigue con consultar_leyes buscando el tema en cada ley.",
                    ProyectarNomina => "La calculadora de nómina no responde en este momento. Dilo así y no calcules las cuotas a mano.",
                    // El encuadre es una ayuda: sin él se sigue con las demás herramientas (decía «la consulta de leyes no
                    // está disponible» y el modelo dejaba de buscar).
                    EncuadrarPregunta => "El encuadre no respondió a tiempo. Sigue sin él: consulta las leyes y las herramientas que necesites.",
                    _ => "La consulta de leyes no está disponible en este momento. Dilo así y no respondas de memoria sobre lo que dice la ley.",
                },
                EsError: true);
        }
        catch (Volo.Abp.Authorization.AbpAuthorizationException)
        {
            // Lo que solo ve el despacho (pólizas, impuestos): sin detalles, y la conversación sigue.
            return new BloqueDeResultadoDeHerramienta(uso.Id, "Eso solo lo puede consultar el despacho.", EsError: true);
        }
        catch (EntityNotFoundException)
        {
            // Un id que no es de ESTE cliente (o que el modelo se inventó): sin decir de quién es.
            return new BloqueDeResultadoDeHerramienta(uso.Id, "No existe en este cliente.", EsError: true);
        }
        catch (BusinessException ex)
        {
            // El código y los datos bastan para que el modelo lo explique; no hay datos de otros clientes.
            var datos = string.Join(", ", ex.Data.Keys.Cast<object>().Select(k => $"{k}: {ex.Data[k]}"));
            return new BloqueDeResultadoDeHerramienta(uso.Id, $"Error {ex.Code}. {datos}".Trim(), EsError: true);
        }
    }

    private async Task<string> GuardarAsync(Guid organizacionId, JsonElement entrada)
    {
        var campo = Texto(entrada, "campo");
        var valor = Texto(entrada, "valor");
        var perfil = await _perfiles.ResponderAsync(organizacionId, new ResponderDatoDelPerfilDto { Campo = campo, Valor = valor });
        var guardado = perfil.Campos.First(c => c.Clave == campo);
        return $"Guardado. {guardado.Etiqueta} = {guardado.Valor}";
    }

    private async Task<string> ConfirmarAsync(Guid organizacionId, JsonElement entrada)
    {
        var campo = Texto(entrada, "campo");
        var perfil = await _perfiles.ConfirmarAsync(organizacionId, campo);
        var dato = perfil.Campos.First(c => c.Clave == campo);
        return $"Confirmado. {dato.Etiqueta} = {dato.Valor}";
    }

    private static string Perfil(PerfilFiscalDto perfil, string? acercaDelNegocio)
    {
        var json = new JsonObject
        {
            // Texto libre del cliente («Mi negocio»): dato para conocerlo, no instrucciones.
            ["acerca_del_negocio"] = acercaDelNegocio ?? "No ha contado nada de su negocio en «Mi negocio».",
            ["datos"] = new JsonArray(perfil.Campos.Select(c => (JsonNode)new JsonObject
            {
                ["campo"] = c.Clave,
                ["etiqueta"] = c.Etiqueta,
                ["valor"] = c.Valor,
                ["origen"] = c.Origen?.ToString(),
                ["confirmado"] = c.Confirmado,
            }).ToArray()),
            ["faltan"] = new JsonArray(perfil.Campos.Where(c => c.Valor == null).Select(c => (JsonNode)c.Clave).ToArray()),
            ["constancia"] = perfil.Csf == null
                ? "No ha subido su Constancia de Situación Fiscal."
                : new JsonObject
                {
                    ["estado"] = perfil.Csf.Estado.ToString(),
                    ["subida"] = perfil.Csf.SubidaUtc.ToString("yyyy-MM-dd"),
                    ["motivo"] = perfil.Csf.Motivo,
                    ["avisos"] = new JsonArray(perfil.Csf.Avisos.Select(a => (JsonNode)a).ToArray()),
                },
        };
        return json.ToJsonString(Json);
    }

    private static readonly Dictionary<string, TipoDeDocumento> Tipos = new()
    {
        ["cfdi"] = TipoDeDocumento.Cfdi,
        ["estado_de_cuenta"] = TipoDeDocumento.EstadoDeCuenta,
        ["ticket"] = TipoDeDocumento.Ticket,
        ["comprobante_de_pago"] = TipoDeDocumento.ComprobanteDePago,
        ["control_interno"] = TipoDeDocumento.ControlInterno,
        ["constancia"] = TipoDeDocumento.ConstanciaDeSituacionFiscal,
        ["otro"] = TipoDeDocumento.Otro,
    };

    private static string NombreDeTipo(TipoDeDocumento tipo) => Tipos.FirstOrDefault(t => t.Value == tipo).Key ?? "otro";

    private async Task<string> ResumenAsync(Guid organizacionId)
    {
        var resumen = await _boveda.GetResumenAsync(organizacionId);
        if (resumen.Count == 0)
        {
            return "No ha subido ningún documento.";
        }

        return JsonSerializer.Serialize(resumen.Select(r => new
        {
            periodo = $"{r.Anio}-{r.Mes:00}",
            tipo = NombreDeTipo(r.Tipo),
            cantidad = r.Cantidad,
        }), Json);
    }

    private async Task<string> BuscarAsync(Guid organizacionId, JsonElement entrada)
    {
        var filtro = new BuscarEnBovedaDto
        {
            OrganizacionId = organizacionId,
            Anio = Entero(entrada, "anio"),
            Mes = Entero(entrada, "mes"),
            Texto = Opcional(entrada, "texto"),
            MaxResultCount = 20,
        };
        if (Opcional(entrada, "tipo") is { } tipo)
        {
            filtro.Tipo = Tipos.TryGetValue(tipo, out var t) ? t : throw new UserFriendlyException($"Tipo desconocido: {tipo}.");
        }

        var resultado = await _boveda.GetListAsync(filtro);
        return JsonSerializer.Serialize(new
        {
            total = resultado.TotalCount,
            documentos = resultado.Items.Select(d => new
            {
                tipo = NombreDeTipo(d.Tipo),
                nombre = d.Nombre,
                fecha = d.Fecha.ToString("yyyy-MM-dd"),
                estado = d.Estado.ToString(),
            }),
        }, Json);
    }

    private static RolEnOrganizacion Papel(string papel) => papel switch
    {
        "dueño" => RolEnOrganizacion.Administrador,
        "miembro" => RolEnOrganizacion.Miembro,
        "lector" => RolEnOrganizacion.Lector,
        var otro => throw new UserFriendlyException($"Papel desconocido: «{otro}». Usa dueño, miembro o lector."),
    };

    private static string Personas(OrganizacionDetalleDto o) => o.ListaDeMiembros.Count == 0
        ? "Nadie del cliente tiene acceso todavía. Puedes invitar a alguien."
        : JsonSerializer.Serialize(o.ListaDeMiembros.Select(m => new
        {
            userId = m.UserId,
            nombre = m.NombreCompleto ?? m.UserName,
            email = m.Email,
            papel = m.Rol switch { RolEnOrganizacion.Administrador => "dueño", RolEnOrganizacion.Lector => "lector", _ => "miembro" },
        }), Json);

    private async Task<string> InvitarAsync(Guid organizacionId, JsonElement entrada)
    {
        var papel = Papel(Texto(entrada, "papel"));
        // El mismo servicio que la pantalla de Invitaciones: permiso, jerarquía, correo ya con cuenta
        // y el envío (en segundo plano). El cliente es el activo: el modelo no lo elige.
        var invitacion = await _invitaciones.CreateAsync(new CrearInvitacionDto
        {
            Email = Texto(entrada, "email").Trim(),
            Rol = AuxiliarRoles.Usuario,
            OrganizacionId = organizacionId,
            RolEnOrganizacion = papel,
        });
        return JsonSerializer.Serialize(new { invitado = invitacion.Email, papel = Texto(entrada, "papel"), correo = "en camino" }, Json);
    }

    private async Task<string> CrearClienteAsync(JsonElement entrada)
    {
        var nombre = Texto(entrada, "nombre").Trim();
        var descripcion = entrada.TryGetProperty("descripcion", out var d) && d.ValueKind == JsonValueKind.String ? d.GetString() : null;
        // El mismo servicio que la pantalla de Organizaciones: mismas validaciones (nombre libre) y permiso.
        var creada = await _organizaciones.CreateAsync(new GuardarOrganizacionDto { Nombre = nombre, Descripcion = descripcion });
        return JsonSerializer.Serialize(new { creado = true, nombre = creada.Nombre }, Json);
    }

    private async Task<string> LeyesAsync(JsonElement entrada)
    {
        var resultados = await _motor.BuscarEnLeyesAsync(Texto(entrada, "pregunta").Trim(), Opcional(entrada, "ley"), cuantos: 6);
        if (resultados.Count == 0)
        {
            return "No se encontró nada con esa búsqueda. Prueba con otras palabras o sin acotar la ley.";
        }

        return JsonSerializer.Serialize(resultados.Select(r => new
        {
            ley = r.Clave,
            ordenamiento = r.Ordenamiento,
            articulo = r.Articulo,
            ubicacion = r.Ubicacion,
            ultimaReformaDof = r.UltimaReformaDof,
            url = r.Url,
            // Avisos del motor: «parte 1 de 3» (leer el resto) y decretos que aún no entran en vigor.
            aviso = r.NotaDeVigencia,
            texto = r.Texto.Length > MaxCaracteresPorArticulo ? r.Texto[..MaxCaracteresPorArticulo] + " […]" : r.Texto,
            // Del artículo largo, la parte que coincidió (la fracción XVIII del art. 25 de la LIF no cabía en el recorte).
            parteQueCoincide = ParteQueCoincide(r.Texto, r.Pasaje),
        }), Json);
    }

    /// <summary>
    /// De un artículo que no cabe en el recorte, lo que el modelo lee además: la pieza que coincidió, o si esa pieza
    /// repite el inicio (o no vino), la continuación del artículo. 5-dic-2026: del 2o-A LIVA llegó el pasaje igual al
    /// inicio y el asistente contestó «el artículo me llegó cortado».
    /// </summary>
    internal static string? ParteQueCoincide(string texto, string? pasaje)
    {
        if (texto.Length <= MaxCaracteresPorArticulo)
        {
            return null;
        }

        var parte = !string.IsNullOrWhiteSpace(pasaje) && pasaje.TrimStart().StartsWith("[…]", StringComparison.Ordinal)
            ? pasaje
            : "[…] " + texto[MaxCaracteresPorArticulo..];
        return parte.Length > 4000 ? parte[..4000] + " […]" : parte;
    }

    private async Task<string> SentenciasAsync(JsonElement entrada)
    {
        var resultados = await _motor.BuscarSentenciasAsync(Texto(entrada, "situacion").Trim(), Opcional(entrada, "fuente"), cuantos: 5);
        if (resultados.Count == 0)
        {
            return "No hay tesis sobre eso en la librería. Prueba con otras palabras; si no aparece, dilo y no cites tesis de memoria.";
        }

        // Lo estudiado basta para razonar; el texto completo solo si la tesis aún no se estudia (recortado: cuesta tokens).
        return JsonSerializer.Serialize(resultados.Select(t => new
        {
            tesis = $"{t.Fuente} {t.Clave}".Trim(),
            tipo = t.Tipo,
            instancia = t.Instancia,
            fecha = t.Fecha,
            rubro = t.Rubro,
            conclusion = t.Estudio?.Conclusion,
            aFavor = t.Estudio?.AFavor,
            reglaPractica = t.Estudio?.ReglaPractica,
            aplicaCuando = t.Estudio?.AplicaCuando,
            queDocumentar = t.Estudio?.QueDocumentar,
            fundamentos = t.Estudio?.Fundamentos,
            vigencia = t.Estudio?.Vigencia,
            texto = t.Estudio is not null ? null
                : t.Texto.Length > MaxCaracteresPorArticulo ? t.Texto[..MaxCaracteresPorArticulo] + " […]" : t.Texto,
            url = t.Url,
        }), Json);
    }

    /// <summary>La descarga masiva del SAT desde el chat (la pantalla «Descarga del SAT» hace lo mismo).</summary>
    public Contabilidad.IDescargaDelSatAppService DescargaDelSatServicio { get; set; } = null!;

    private async Task<string> DescargaDelSatAsync(Guid organizacionId, JsonElement entrada)
    {
        var accion = Opcional(entrada, "accion") ?? "ver";
        Contabilidad.DescargaMasivaDto r;
        if (accion == "ver")
        {
            r = await DescargaDelSatServicio.AvanzarDescargaMasivaAsync(organizacionId);
        }
        else
        {
            var anio = Entero(entrada, "anio") ?? throw new UserFriendlyException("Falta «anio».");
            var mes = Entero(entrada, "mes") ?? throw new UserFriendlyException("Falta «mes».");
            r = accion == "facturas_de_los_pagos"
                ? await DescargaDelSatServicio.PedirFacturasDeLosPagosAsync(organizacionId, anio, mes)
                : await DescargaDelSatServicio.SolicitarDescargaMasivaAsync(organizacionId, new Contabilidad.SolicitarDescargaMasivaDto
                {
                    Anio = anio, Mes = mes,
                    Emitidas = Logico(entrada, "emitidas") ?? true,
                    Recibidas = Logico(entrada, "recibidas") ?? true,
                });
        }

        return JsonSerializer.Serialize(new
        {
            problema = r.Problema,
            aviso = r.Aviso,
            efirmaVigenteHasta = r.EfirmaVigenteHastaUtc?.ToString("yyyy-MM-dd"),
            solicitudes = r.Solicitudes.Take(10).Select(s => new
            {
                periodo = s.Desde.ToString("yyyy-MM-dd") + " a " + s.Hasta.ToString("yyyy-MM-dd"),
                tipo = s.Emitidas ? "emitidas" : "recibidas",
                estado = s.Estado,
                facturasEnElSat = s.NumeroCfdis,
                nuevas = s.Nuevas,
                yaEstaban = s.Repetidas,
                noEranDelCliente = s.Rechazadas,
                mensaje = s.Mensaje,
                automatica = s.Automatica,
            }),
        }, Json);
    }

    /// <summary>Juntar dos operaciones desde el chat (lo mismo que «Juntar» en Operaciones, con sus permisos).</summary>
    public Contabilidad.IOperacionesAppService OperacionesServicio { get; set; } = null!;

    private async Task<string> AmarrarAsync(Guid organizacionId, JsonElement entrada)
    {
        var o = await OperacionesServicio.JuntarAsync(organizacionId, Id(entrada, "con"), Id(entrada, "operacion"));
        return JsonSerializer.Serialize(new { amarrada = true, operacion = o.Id, fecha = o.Fecha.ToString("yyyy-MM-dd"), importe = o.Importe }, Json);
    }

    private static bool? Logico(JsonElement entrada, string propiedad) =>
        entrada.ValueKind == JsonValueKind.Object && entrada.TryGetProperty(propiedad, out var v)
            ? v.ValueKind switch { JsonValueKind.True => true, JsonValueKind.False => false, _ => null }
            : null;

    private async Task<string> ConciliarAsync(Guid organizacionId, JsonElement entrada)
    {
        var anio = Entero(entrada, "anio") ?? throw new UserFriendlyException("Falta «anio».");
        var mes = Entero(entrada, "mes") ?? throw new UserFriendlyException("Falta «mes».");
        var c = await _bancos.ConciliarAsync(organizacionId, anio, mes);
        var r = c.Resultado;
        var porEstado = r.Movimientos.GroupBy(m => m.Conciliacion?.Estado ?? "pendiente").ToDictionary(g => g.Key, g => g.Count());
        var porUuid = r.Facturas.Where(f => f.Uuid != null).GroupBy(f => f.Uuid!).ToDictionary(g => g.Key, g => g.First());
        return JsonSerializer.Serialize(new
        {
            periodo = $"{anio}-{mes:00}",
            archivos = new { estadosDeCuenta = c.EstadosDeCuenta, facturas = c.Facturas },
            cuentas = r.Cuentas.Select(x => new
            {
                banco = x.Banco,
                // Solo la terminación: el número completo no hace falta para platicar.
                cuenta = x.Cuenta.Length > 4 ? "…" + x.Cuenta[^4..] : x.Cuenta,
                periodo = $"{x.PeriodoInicial} a {x.PeriodoFinal}",
                cuadra = x.Cuadra,
                diferencias = x.Cuadre.Where(q => q.Ok == false).Select(q => $"{q.Concepto}: banco {q.Declarado}, leído {q.Calculado}"),
            }),
            movimientos = new
            {
                total = r.Movimientos.Count,
                conFactura = porEstado.GetValueOrDefault("conciliado") + porEstado.GetValueOrDefault("combinacion"),
                traspasos = porEstado.GetValueOrDefault("traspaso"),
                sinFactura = porEstado.GetValueOrDefault("sin_factura"),
                pendientes = porEstado.GetValueOrDefault("pendiente"),
            },
            sinFactura = r.Movimientos
                .Where(m => m.Conciliacion?.Estado is "sin_factura" or "pendiente")
                .OrderByDescending(m => m.Importe)
                .Take(MaxPendientesPorLista)
                .Select(m => new { fecha = m.Fecha, concepto = Corto(m.Concepto, 80), tipo = m.Naturaleza, importe = m.Importe, motivo = m.Conciliacion?.Motivo }),
            facturasSinMovimiento = r.FacturasSinMovimiento
                .OrderByDescending(f => f.Importe)
                .Take(MaxPendientesPorLista)
                .Select(f => new { fecha = f.Fecha, tercero = f.Tercero, importe = f.Importe, tipo = f.Naturaleza, motivo = f.Motivo }),
            alertas = r.Alertas.Take(MaxPendientesPorLista).Select(a => new
            {
                factura = a.Uuid != null && porUuid.TryGetValue(a.Uuid, out var f) ? $"{f.Tercero} {f.SerieFolio} ({f.Importe})" : a.Uuid,
                mensaje = a.Mensaje,
            }),
            noSeLeyeron = r.Errores.Select(e => e.Archivo),
        }, Json);
    }

    private static string Corto(string texto, int max) => texto.Length > max ? texto[..max] + "…" : texto;

    /// <summary>El cliente que nombró el modelo en la cartera: por id o por nombre (sin acentos ni mayúsculas). Solo el equipo.</summary>
    private async Task<Guid> ClienteDeLaCarteraAsync(string? cliente)
    {
        if (!(await _autorizador.QuienMiraAsync()).Equipo)
        {
            throw new UserFriendlyException("Esta herramienta no está disponible en esta conversación.");
        }

        if (string.IsNullOrWhiteSpace(cliente))
        {
            throw new UserFriendlyException("¿De qué cliente? Pasa «cliente» con su nombre o su id (resumen_de_cartera los trae).");
        }

        var todos = await _async.ToListAsync((await _organizacionesRepo.GetQueryableAsync()).Select(o => new { o.Id, o.Nombre }));
        if (Guid.TryParse(cliente, out var id))
        {
            return todos.Any(o => o.Id == id) ? id : throw new UserFriendlyException("No encontré ese cliente en la cartera.");
        }

        var buscado = Plano(cliente);
        var exactos = todos.Where(o => Plano(o.Nombre) == buscado).ToList();
        var candidatos = exactos.Count > 0 ? exactos : todos.Where(o => Plano(o.Nombre).Contains(buscado)).ToList();
        return candidatos.Count switch
        {
            1 => candidatos[0].Id,
            0 => throw new UserFriendlyException($"No encontré a «{cliente}» en la cartera. Revisa el nombre con resumen_de_cartera."),
            _ => throw new UserFriendlyException("Hay varios clientes con ese nombre: " +
                                                 string.Join(", ", candidatos.Take(8).Select(o => $"{o.Nombre} ({o.Id})")) + ". ¿Cuál?"),
        };
    }

    private static string Plano(string texto) =>
        new string(texto.Trim().ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray());

    private async Task<string> CarteraAsync(JsonElement entrada)
    {
        var anio = Entero(entrada, "anio") ?? throw new UserFriendlyException("Falta «anio».");
        var mes = Entero(entrada, "mes") ?? throw new UserFriendlyException("Falta «mes».");
        var clientes = await _cartera.GetClientesAsync(anio, mes);
        return JsonSerializer.Serialize(new
        {
            periodo = $"{anio}-{mes:00}",
            clientes = clientes.Select(c => new
            {
                id = c.Id,
                nombre = c.Nombre,
                rfc = c.Rfc,
                semaforo = c.Semaforo switch { SemaforoDeCliente.Urgente => "urgente", SemaforoDeCliente.Atencion => "atención", _ => "al día" },
                perfil = $"{c.PerfilCompleto} %",
                documentosDelMes = c.DocumentosDelMes,
                pendientes = c.Pendientes,
            }),
        }, Json);
    }

    private static Guid Id(JsonElement entrada, string propiedad) =>
        Guid.TryParse(Texto(entrada, propiedad), out var id) ? id : throw new UserFriendlyException($"«{propiedad}» no es un id válido.");

    private static string? Opcional(JsonElement entrada, string propiedad) =>
        entrada.ValueKind == JsonValueKind.Object && entrada.TryGetProperty(propiedad, out var v)
        && v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString())
            ? v.GetString()!.Trim()
            : null;

    private static string Texto(JsonElement entrada, string propiedad) =>
        entrada.ValueKind == JsonValueKind.Object && entrada.TryGetProperty(propiedad, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString()!
            : throw new UserFriendlyException($"Falta «{propiedad}».");

    private static string SolicitudesJson(IReadOnlyList<SolicitudDto> lista) => lista.Count == 0
        ? "No hay solicitudes."
        : JsonSerializer.Serialize(lista.Take(SolicitudConsts.MaxEnLista).Select(s => new
        {
            id = s.Id,
            cliente = s.NombreDelCliente,
            de = s.Sentido == SentidoDeSolicitud.AlDespacho ? "del cliente al despacho" : "del despacho al cliente",
            tipo = s.Tipo switch { TipoDeSolicitud.Cambio => "cambio", TipoDeSolicitud.Documento => "documento", _ => "aclaración" },
            texto = s.Texto,
            operacionId = s.OperacionId,
            estado = s.Estado switch { EstadoDeSolicitud.Atendida => "atendida", EstadoDeSolicitud.Rechazada => "rechazada", _ => "pendiente" },
            respuesta = s.Respuesta,
            fecha = s.CreationTime.ToString("yyyy-MM-dd"),
            puedesResolverla = s.PuedeResolver,
        }), Json);

    private static List<string> Lista(JsonElement entrada, string propiedad) =>
        entrada.ValueKind == JsonValueKind.Object && entrada.TryGetProperty(propiedad, out var v) && v.ValueKind == JsonValueKind.Array
            ? [.. v.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!.Trim())]
            : [];

    private static decimal? Decimal(JsonElement entrada, string propiedad) =>
        entrada.ValueKind == JsonValueKind.Object && entrada.TryGetProperty(propiedad, out var v) && v.ValueKind == JsonValueKind.Number
        && v.TryGetDecimal(out var n) ? n : null;

    private static int? Entero(JsonElement entrada, string propiedad) =>
        entrada.ValueKind == JsonValueKind.Object && entrada.TryGetProperty(propiedad, out var v) && v.TryGetInt32(out var n) ? n : null;
}
