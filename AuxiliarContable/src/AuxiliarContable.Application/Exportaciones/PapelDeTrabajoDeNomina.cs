using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Volo.Abp;

namespace AuxiliarContable.Exportaciones;

/// <summary>
/// El papel de trabajo de una proyección de nómina (pedido 29-nov-2026): un libro que el contador puede seguir usando.
/// Cambia el salario, el número de trabajadores, la prima de riesgo o escribe las horas extra de marzo, y el ISR, el
/// SBC, las cuotas del IMSS, el INFONAVIT, el ISN y el costo se recalculan solos, porque todo es fórmula.
///
/// Las fórmulas siguen paso a paso a la calculadora del motor (servicio/nomina.py y proyeccion_nomina.py), con sus
/// mismos redondeos, y las tablas (tarifa del ISR, subsidio, cesantía y vejez, tasas del IMSS) son las que el motor
/// devolvió: así el libro da lo mismo que el motor, y las pruebas lo cotejan. Sin Claude.
///
/// Se arma con el lenguaje de <see cref="CalculoDeArchivo"/> (renglones con id y fórmulas con ids), así que el
/// resumen del modelo puede ligar sus propias cuentas a estas hojas (p. ej. <c>nom_costo</c>).
/// </summary>
public static class PapelDeTrabajoDeNomina
{
    /// <summary>Hojas y tablas que agrega (cuentan aparte del límite del modelo).</summary>
    public const int Hojas = 7;
    public const int Tablas = 4;
    public const int MaxGrupos = 6;

    public const string HojaDeDatos = "Datos de la nómina";
    public const string HojaDeCosto = "Costo de la nómina";
    public const string HojaPorTrabajador = "Por trabajador";

    private static readonly string[] Meses =
        ["Enero", "Febrero", "Marzo", "Abril", "Mayo", "Junio", "Julio", "Agosto", "Septiembre", "Octubre", "Noviembre", "Diciembre"];

    public sealed record Papel(List<HojaDeCalculoPedida> Hojas, List<TablaDeApoyo> Tablas, List<ResultadoDelResumen> Resumen, GraficaPedida? Grafica);

    /// <summary>Percepciones que solo se pagan si se dan; el renglón va siempre (en ceros) para poder escribirlas después.</summary>
    private sealed record Otra(string Tipo, string Nombre, string Imss, string Nota);

    private static readonly Otra[] Otras =
    [
        new("puntualidad", "Premio de puntualidad", "premio",
            "ISR: gravado (art. 94 LISR). IMSS e INFONAVIT: integra lo que pase del 10 % del SBC (art. 27-VII LSS). ISN: grava."),
        new("asistencia", "Premio de asistencia", "premio",
            "ISR: gravado (art. 94 LISR). IMSS e INFONAVIT: integra lo que pase del 10 % del SBC (art. 27-VII LSS). ISN: grava."),
        new("despensa", "Despensa (vales)", "despensa",
            "ISR: previsión social exenta (art. 93-VIII LISR) si sueldo + previsión no pasan de 7 UMA anuales; si pasan, exenta hasta 1 UMA anual. IMSS: integra lo que pase del 40 % de la UMA (art. 27-VI LSS). ISN: según el estado."),
        new("bono", "Bono o gratificación", "integra", "ISR: gravado. IMSS e INFONAVIT: integra (art. 27 LSS). ISN: grava."),
        new("comisiones", "Comisiones", "integra", "ISR: gravado. IMSS e INFONAVIT: integra como parte variable (art. 30-II LSS). ISN: grava."),
        new("otra", "Otra percepción", "integra", "Tratada como gravada e integrante del SBC. Si es previsión social, pásala al renglón de despensa."),
    ];

    /// <summary>Del resultado de /nomina/proyeccion (con «tablas»), las hojas, las tablas, el resumen y la gráfica.</summary>
    public static Papel Armar(JsonElement r, bool mesPorMes)
    {
        if (!r.TryGetProperty("tablas", out var tablas) || !r.TryGetProperty("grupos", out var gruposJson))
        {
            throw new UserFriendlyException("La calculadora de nómina no devolvió sus tablas; vuelve a intentarlo en un momento.");
        }

        var grupos = gruposJson.EnumerateArray().ToList();
        if (grupos.Count is 0 or > MaxGrupos)
        {
            throw new UserFriendlyException($"El papel de trabajo de la nómina lleva de 1 a {MaxGrupos} grupos de trabajadores (puestos).");
        }

        var anio = (int)Num(r, "anio", DateTime.Today.Year);
        var cons = r.GetProperty("constantes");
        var frontera = Cad(cons, "zona") == "frontera";
        var smg = Num(cons, frontera ? "salario_minimo_frontera" : "salario_minimo", Num(cons, "salario_minimo", 0));
        var uma = Num(cons, "uma_diaria", 0);
        var prima = Num(cons, "prima_riesgo", 0.5);
        var isn = r.TryGetProperty("isn", out var i) ? i : default;
        var tasaIsn = isn.ValueKind == JsonValueKind.Object && isn.TryGetProperty("tasa", out var t) && t.ValueKind == JsonValueKind.Number ? t.GetDouble() : 0;
        var estado = isn.ValueKind == JsonValueKind.Object ? Cad(isn, "estado") : null;
        var ingresos = r.TryGetProperty("ingresos_anuales", out var ing) && ing.ValueKind == JsonValueKind.Number ? ing.GetDouble() : 0;
        var sub = tablas.GetProperty("subsidio");
        var imss = tablas.GetProperty("imss");
        double Tasa(string ramo, int k) => imss.GetProperty(ramo)[k].ValueKind == JsonValueKind.Number ? imss.GetProperty(ramo)[k].GetDouble() : 0;
        var plegada = !mesPorMes;

        // ---- Datos (todo lo amarillo se puede cambiar) -------------------------------------------------------------
        var datos = new List<RenglonDeCalculo>
        {
            T("Datos generales"),
            V("nom_anio", "Ejercicio", anio, "entero", null),
            V("nom_uma", "UMA diaria", uma, "moneda", "INEGI. Si la del año aún no se publica, es la última conocida: cámbiala aquí y todo se recalcula."),
            V("nom_smg", frontera ? "Salario mínimo diario (zona libre de la frontera norte)" : "Salario mínimo diario (zona general)", smg, "moneda",
                "CONASAMI. Si el del año aún no se publica, es el último conocido: cámbialo aquí."),
            V("nom_prima_rt", "Prima de riesgo de trabajo de la empresa", prima / 100, "porcentaje",
                "La de tu aviso al IMSS. Sin giro se usó la mínima de 0.50 % (art. 74 LSS); una empresa nueva cotiza con la prima media de su clase (art. 73 LSS)."),
            V("nom_isn_tasa", "Tasa del impuesto sobre nóminas" + (estado is null ? "" : $" ({estado})"), tasaIsn, "porcentaje",
                "Ley de hacienda del estado. Grava el total de las percepciones (revisa si tu estado excluye la previsión social)."),
        };
        if (ingresos > 0)
        {
            datos.Add(V("nom_ingresos", "Ingresos anuales de la empresa (para el %)", ingresos, "moneda", null));
        }

        var dobles = Num(tablas, "extra_dobles_semana", 9);
        datos.AddRange([
            T("Parámetros de ley (actualízalos cuando se publiquen los del año)"),
            V("nom_tope_sbc_uma", "Tope del SBC (veces la UMA)", Num(tablas, "tope_sbc_uma", 25), "entero", "Art. 28 LSS."),
            V("nom_ex_ag_uma", "Aguinaldo exento de ISR (UMA)", Num(tablas, "exento_aguinaldo_uma", 30), "entero", "Art. 93-XIV LISR."),
            V("nom_ex_pv_uma", "Prima vacacional exenta de ISR (UMA)", Num(tablas, "exento_prima_vacacional_uma", 15), "entero", "Art. 93-XIV LISR."),
            V("nom_jornada", "Horas de la jornada diaria", Num(tablas, "horas_jornada", 8), "numero", "Art. 61 LFT (para el valor de la hora extra)."),
            V("nom_extra_dobles", "Horas extra dobles por semana", dobles, "entero", "Arts. 66 y 68 LFT; lo que pase se paga triple."),
            V("nom_sub_pct", "Subsidio para el empleo (% de la UMA mensual)", Num(sub, "pct", 0) / 100, "porcentaje", "Decreto DOF 31-12-2025."),
            V("nom_sub_pct_ene", "Subsidio en enero (%)", Num(sub, "pct_enero", 0) / 100, "porcentaje", "En enero, con la UMA del año anterior."),
            V("nom_sub_uma", "UMA mensual para el subsidio", Num(sub, "uma_mensual", 0), "moneda", null),
            V("nom_sub_uma_ene", "UMA mensual para el subsidio de enero", Num(sub, "uma_mensual_enero", 0), "moneda", null),
            V("nom_sub_tope", "Tope de ingresos mensuales para el subsidio", Num(sub, "tope_mensual", 0), "moneda", null),
            T("Cuotas del IMSS e INFONAVIT (arts. 25, 106, 107, 147, 168 y 211 LSS; 29-II Ley del INFONAVIT)"),
            V("nom_cf_p", "Enfermedad y maternidad: cuota fija, patrón (sobre la UMA)", Tasa("cuota_fija", 0), "porcentaje", null),
            V("nom_exc_p", "Excedente de 3 UMA, patrón", Tasa("excedente", 0), "porcentaje", null),
            V("nom_exc_o", "Excedente de 3 UMA, trabajador", Tasa("excedente", 1), "porcentaje", null),
            V("nom_din_p", "Prestaciones en dinero, patrón", Tasa("dinero", 0), "porcentaje", null),
            V("nom_din_o", "Prestaciones en dinero, trabajador", Tasa("dinero", 1), "porcentaje", null),
            V("nom_pen_p", "Gastos médicos de pensionados, patrón", Tasa("pensionados", 0), "porcentaje", null),
            V("nom_pen_o", "Gastos médicos de pensionados, trabajador", Tasa("pensionados", 1), "porcentaje", null),
            V("nom_iv_p", "Invalidez y vida, patrón", Tasa("invalidez_vida", 0), "porcentaje", null),
            V("nom_iv_o", "Invalidez y vida, trabajador", Tasa("invalidez_vida", 1), "porcentaje", null),
            V("nom_guard_p", "Guarderías y prestaciones sociales, patrón", Tasa("guarderias", 0), "porcentaje", null),
            V("nom_ret_p", "Retiro, patrón", Tasa("retiro", 0), "porcentaje", null),
            V("nom_cv_o", "Cesantía y vejez, trabajador", Tasa("cesantia_vejez", 1), "porcentaje",
                "La patronal sale de la tabla de cesantía y vejez según el SBC (hoja Tablas)."),
            V("nom_ceav_sm", "Cesantía y vejez, patrón, si gana el salario mínimo", Num(tablas.GetProperty("ceav"), "salario_minimo_pct", 3.15) / 100, "porcentaje", null),
            V("nom_inf_p", "INFONAVIT, patrón", Tasa("infonavit", 0), "porcentaje", null),
        ]);

        var percepciones = new List<RenglonDeCalculo>
        {
            Vs("nom_mes", "Número de mes", Enumerable.Range(1, 12).Select(m => (double?)m).ToList(), "texto", null),
            Vs("nom_dias", "Días del mes", Enumerable.Range(1, 12).Select(m => (double?)DateTime.DaysInMonth(anio, m)).ToList(), "dias", null),
            F("nom_semanas", "Semanas del mes (para los topes de horas extra)", "REDONDEAR.MAS(nom_dias / 7; 0)", "entero", null),
        };
        var isr = new List<RenglonDeCalculo>();
        var cuotas = new List<RenglonDeCalculo>();
        var isnHoja = new List<RenglonDeCalculo> { T("Qué grava el impuesto sobre nóminas (todos los trabajadores)") };
        var costo = new List<RenglonDeCalculo>();
        // Pedido del dueño (3-dic-2026): de cada trabajador, del salario diario al costo, y al final el de todos.
        var porTrabajador = new List<RenglonDeCalculo>();
        var porConcepto = new Dictionary<string, List<string>>();   // concepto de la base del ISN -> «nomN_x * nomN_cuantos»

        void Suma(string concepto, string expr)
        {
            if (!porConcepto.TryGetValue(concepto, out var l))
            {
                porConcepto[concepto] = l = [];
            }

            l.Add(expr);
        }

        for (var gi = 0; gi < grupos.Count; gi++)
        {
            var g = grupos[gi];
            var p = $"nom{gi + 1}_";
            var puesto = Cad(g, "puesto") ?? $"Grupo {gi + 1}";
            var entrada = g.TryGetProperty("otras_entrada", out var oe) && oe.ValueKind == JsonValueKind.Array ? oe.EnumerateArray().ToList() : [];
            List<double?> PorMes(string tipo) => Enumerable.Range(1, 12).Select(m => (double?)Math.Round(entrada
                .Where(o => Cad(o, "tipo") == tipo)
                .Sum(o => Num(o, "mensual", 0) + ((int)Num(o, "mes", 12) == m ? Num(o, "anual", 0) : 0)), 2)).ToList();
            List<double?> Horas(string campo) => Enumerable.Range(1, 12).Select(_ => (double?)entrada
                .Where(o => Cad(o, "tipo") == "horas_extra").Sum(o => Num(o, campo, 0))).ToList();
            var otras = Otras.Where(o => o.Tipo != "otra" || entrada.Any(e => Cad(e, "tipo") == "otra")).ToList();

            // Datos del grupo y su salario base de cotización
            datos.AddRange([
                T($"{puesto}: datos del grupo"),
                V(p + "cuantos", "Número de trabajadores", Num(g, "cuantos", 1), "entero", null),
                V(p + "sd", "Salario diario", Num(g, "salario_diario", smg), "moneda", null),
                V(p + "antig", "Años de servicio cumplidos", Num(g, "antiguedad_anios", 1), "numero", "Con esto salen los días de vacaciones (art. 76 LFT)."),
                V(p + "dias_ag", "Días de aguinaldo", Num(g, "dias_aguinaldo", 15), "entero", "Mínimo 15 (art. 87 LFT); se paga en diciembre."),
                V(p + "pv_pct", "Prima vacacional", Num(g, "prima_vacacional_pct", 25) / 100, "porcentaje", "Mínimo 25 % (art. 80 LFT)."),
                V(p + "mes_vac", "Mes en que se paga la prima vacacional (1 a 12)", Num(g, "mes_vacaciones", 6), "entero", null),
                F(p + "anios", "Años para la tabla de vacaciones", $"MAX(1; ENTERO({p}antig))", "entero", null),
                F(p + "dias_vac", "Días de vacaciones del año cumplido (los de la prima)", $"BUSCARV({p}anios; tabla_vacaciones; 2; VERDADERO)", "dias",
                    "Art. 76 LFT. El descanso ya está pagado dentro del sueldo; lo que se suma es la prima."),
                F(p + "dias_vac_sbc", "Días de vacaciones del año de servicio que corre (los del SBC)", $"BUSCARV({p}anios + 1; tabla_vacaciones; 2; VERDADERO)", "dias", null),
                F(p + "factor", "Factor de integración", $"REDONDEAR((365 + {p}dias_ag + {p}dias_vac_sbc * {p}pv_pct) / 365; 4)", "factor",
                    "(365 + días de aguinaldo + días de vacaciones × prima vacacional) / 365 (art. 27 LSS)."),
                F(p + "sdi_fijo", "Salario diario integrado, parte fija", $"REDONDEAR({p}sd * {p}factor; 2)", "moneda", null),
                F(p + "sbc_fijo", "SBC de la parte fija", $"MIN(MAX({p}sdi_fijo; nom_smg); nom_uma * nom_tope_sbc_uma)", "moneda", null),
            ]);
            var ints = new List<string>();
            foreach (var o in otras)
            {
                var anual = p + o.Tipo;      // el renglón de la hoja Percepciones: aquí, su total del año
                var f = o.Imss switch
                {
                    "premio" => $"MAX(0; {anual} / 365 - 0.10 * {p}sbc_fijo)",
                    "despensa" => $"MAX(0; {anual} / 365 - 0.40 * nom_uma)",
                    _ => $"{anual} / 365",
                };
                datos.Add(F(p + o.Tipo + "_int", $"{o.Nombre}: parte diaria que integra el SBC", f, "moneda", o.Nota));
                ints.Add(p + o.Tipo + "_int");
            }

            datos.AddRange([
                F(p + "variable", "Parte variable diaria que integra el SBC", string.Join(" + ", ints), "moneda", "Art. 30-II LSS: las percepciones variables del año entre 365."),
                F(p + "sdi", "Salario diario integrado", $"REDONDEAR({p}sd * {p}factor + {p}variable; 2)", "moneda", null),
                F(p + "sbc", "Salario base de cotización (IMSS e INFONAVIT)", $"REDONDEAR(MIN(MAX({p}sdi; nom_smg); nom_uma * nom_tope_sbc_uma); 2)", "moneda",
                    "Arts. 27 y 28 LSS: no menos del salario mínimo ni más de 25 UMA."),
                F(p + "minimo", "¿Gana el salario mínimo? (1 = sí)", $"SI({p}sd <= nom_smg + 0.005; 1; 0)", "entero",
                    "Si sí: el patrón paga también la cuota obrera (art. 36 LSS) y no se le retiene ISR por ese salario (art. 96 LISR)."),
                F(p + "ceav", "Cesantía y vejez, cuota patronal", $"SI({p}sbc <= nom_smg + 0.005; nom_ceav_sm; BUSCARV({p}sbc / nom_uma; tabla_ceav; 2; VERDADERO))", "porcentaje",
                    "Tabla gradual del transitorio Segundo, DOF 16-12-2020, según el SBC en veces la UMA."),
                F(p + "prev_exenta", "¿La despensa queda toda exenta de ISR? (1 = sí)", $"SI({p}sd * 365 + {p}despensa <= 7 * nom_uma * 365; 1; 0)", "entero",
                    "Art. 93, penúltimo párrafo, LISR: sueldo + previsión social hasta 7 UMA anuales."),
            ]);

            // Percepciones del mes (por trabajador), con lo exento y lo gravado de ISR
            percepciones.AddRange([
                T($"{puesto}: percepciones de un trabajador"),
                F(p + "sueldo", "Sueldo (salario diario × días del mes)", $"REDONDEAR({p}sd * nom_dias; 2)", "moneda", "Incluye el pago de los días de vacaciones."),
                F(p + "aguinaldo", "Aguinaldo", $"SI(nom_mes = 12; REDONDEAR({p}sd * {p}dias_ag; 2); 0)", "moneda", "Art. 87 LFT: a más tardar el 20 de diciembre."),
                F(p + "prima_vac", "Prima vacacional", $"SI(nom_mes = {p}mes_vac; REDONDEAR({p}sd * {p}dias_vac * {p}pv_pct; 2); 0)", "moneda",
                    "Art. 80 LFT. Es de ley aunque no se haya mencionado."),
                Vs(p + "hd", "Horas extra dobles del mes (escríbelas)", Horas("horas_dobles_mes"), "numero", "Art. 67 LFT."),
                Vs(p + "ht", "Horas extra triples del mes (escríbelas)", Horas("horas_triples_mes"), "numero", "Art. 68 LFT."),
                F(p + "hd_ef", "Horas dobles dentro del tope semanal", $"MIN({p}hd; nom_extra_dobles * nom_semanas)", "numero", null),
                F(p + "ht_ef", "Horas que se pagan triples", $"{p}ht + MAX(0; {p}hd - nom_extra_dobles * nom_semanas)", "numero", null),
                F(p + "he", "Horas extra", $"REDONDEAR({p}sd / nom_jornada * (2 * {p}hd_ef + 3 * {p}ht_ef); 2)", "moneda", null),
            ]);
            foreach (var o in otras)
            {
                percepciones.Add(Vs(p + o.Tipo, o.Nombre + " (escribe el importe del mes)", PorMes(o.Tipo), "moneda", o.Nota));
            }

            var suma = string.Join(" + ", new[] { "sueldo", "aguinaldo", "prima_vac", "he" }.Concat(otras.Select(o => o.Tipo)).Select(x => p + x));
            percepciones.AddRange([
                F(p + "total", "Total de percepciones", $"REDONDEAR({suma}; 2)", "moneda", null),
                F(p + "ex_ag", "Exento: aguinaldo", $"REDONDEAR(MIN({p}aguinaldo; nom_ex_ag_uma * nom_uma); 2)", "moneda", "Hasta 30 UMA (art. 93-XIV LISR)."),
                F(p + "ex_pv", "Exento: prima vacacional", $"REDONDEAR(MIN({p}prima_vac; nom_ex_pv_uma * nom_uma); 2)", "moneda", "Hasta 15 UMA (art. 93-XIV LISR)."),
                F(p + "ex_he", "Exento: horas extra",
                    $"REDONDEAR(SI({p}minimo = 1; {p}sd / nom_jornada * 2 * {p}hd_ef; MIN(0.5 * {p}sd / nom_jornada * 2 * {p}hd_ef; 5 * nom_smg * nom_semanas)); 2)", "moneda",
                    "Art. 93-I LISR: todo si gana el mínimo; si no, el 50 % hasta 5 salarios mínimos por semana (solo las dobles dentro del límite)."),
                F(p + "ex_desp", "Exento: despensa", $"REDONDEAR(SI({p}prev_exenta = 1; {p}despensa; MIN({p}despensa; nom_uma * 365 / 12)); 2)", "moneda", null),
                F(p + "exento", "Total exento de ISR", $"{p}ex_ag + {p}ex_pv + {p}ex_he + {p}ex_desp", "moneda", null),
                F(p + "gravado", "Total gravado de ISR", $"{p}total - {p}exento", "moneda", "Art. 94 LISR."),
            ]);

            // ISR del mes (art. 96): tarifa mensual; febrero con la tarifa de sus días
            isr.AddRange([
                T($"{puesto}: ISR de un trabajador"),
                F(p + "isr_li", "Límite inferior", $"SI({p}gravado < 0.01; 0; SI(nom_dias >= 30; BUSCARV({p}gravado; tarifa_isr; 1; VERDADERO); BUSCARV({p}gravado; tarifa_isr_feb; 1; VERDADERO)))", "moneda", null, sinTotal: true),
                F(p + "isr_cf", "Cuota fija", $"SI({p}gravado < 0.01; 0; SI(nom_dias >= 30; BUSCARV({p}gravado; tarifa_isr; 3; VERDADERO); BUSCARV({p}gravado; tarifa_isr_feb; 3; VERDADERO)))", "moneda", null, sinTotal: true),
                F(p + "isr_pct", "% sobre el excedente", $"SI({p}gravado < 0.01; 0; SI(nom_dias >= 30; BUSCARV({p}gravado; tarifa_isr; 4; VERDADERO); BUSCARV({p}gravado; tarifa_isr_feb; 4; VERDADERO)) / 100)", "porcentaje", null),
                F(p + "isr_tarifa", "ISR según la tarifa", $"SI({p}gravado < 0.01; 0; REDONDEAR({p}isr_cf + ({p}gravado - {p}isr_li) * {p}isr_pct; 2))", "moneda", "Art. 96 LISR; Anexo 8 RMF."),
                F(p + "subsidio", "(−) Subsidio para el empleo",
                    $"SI(nom_dias >= 30; SI({p}gravado > nom_sub_tope; 0; SI(nom_mes = 1; REDONDEAR(nom_sub_uma_ene * nom_sub_pct_ene; 2); REDONDEAR(nom_sub_uma * nom_sub_pct; 2))); " +
                    $"SI(REDONDEAR({p}gravado / nom_dias * 30.4; 2) > nom_sub_tope; 0; REDONDEAR(REDONDEAR(nom_sub_uma * nom_sub_pct; 2) / 30.4 * nom_dias; 2)))", "moneda",
                    "Decreto del subsidio para el empleo: si el ingreso del mes no pasa del tope."),
                F(p + "isr_ret", "ISR a retener a un trabajador",
                    $"SI(Y({p}minimo = 1; {p}gravado <= {p}sueldo + 0.005); 0; MAX(0; REDONDEAR({p}isr_tarifa - {p}subsidio; 2)))", "moneda",
                    "A quien solo gana el salario mínimo no se le retiene (art. 96 LISR, segundo párrafo)."),
                F(p + "isr_grupo", $"ISR retenido: {puesto} (todos)", $"REDONDEAR({p}isr_ret * {p}cuantos; 2)", "moneda", null),
            ]);

            // Cuotas del mes (por trabajador; si gana el mínimo, la obrera la paga el patrón)
            string Cuota(string base_, string tasaPatron, string? tasaObrera) => tasaObrera is null
                ? $"REDONDEAR({base_} * nom_dias * {tasaPatron}; 2)"
                : $"REDONDEAR({base_} * nom_dias * {tasaPatron}; 2) + SI({p}minimo = 1; REDONDEAR({base_} * nom_dias * {tasaObrera}; 2); 0)";
            cuotas.AddRange([
                T($"{puesto}: cuotas de un trabajador (SBC de la hoja de datos)"),
                F(p + "exc_base", "SBC que excede de 3 UMA", $"MAX(0; {p}sbc - 3 * nom_uma)", "moneda", null, sinTotal: true),
                F(p + "cf", "Enfermedad y maternidad: cuota fija", Cuota("nom_uma", "nom_cf_p", null), "moneda", "Art. 106-I LSS: sobre la UMA, por trabajador."),
                F(p + "exc_p", "Enfermedad y maternidad: excedente de 3 UMA", Cuota(p + "exc_base", "nom_exc_p", "nom_exc_o"), "moneda", "Art. 106-II LSS."),
                F(p + "din_p", "Prestaciones en dinero", Cuota(p + "sbc", "nom_din_p", "nom_din_o"), "moneda", "Art. 107 LSS."),
                F(p + "pen_p", "Gastos médicos de pensionados", Cuota(p + "sbc", "nom_pen_p", "nom_pen_o"), "moneda", "Art. 25 LSS."),
                F(p + "iv_p", "Invalidez y vida", Cuota(p + "sbc", "nom_iv_p", "nom_iv_o"), "moneda", "Art. 147 LSS."),
                F(p + "rt", "Riesgo de trabajo", Cuota(p + "sbc", "nom_prima_rt", null), "moneda", "Arts. 71-74 LSS."),
                F(p + "guard", "Guarderías y prestaciones sociales", Cuota(p + "sbc", "nom_guard_p", null), "moneda", "Art. 211 LSS."),
                F(p + "ret", "Retiro", Cuota(p + "sbc", "nom_ret_p", null), "moneda", "Art. 168-I LSS."),
                F(p + "cv", "Cesantía y vejez (patrón)", Cuota(p + "sbc", p + "ceav", "nom_cv_o"), "moneda", "Art. 168-II LSS y la tabla gradual."),
                F(p + "inf", "INFONAVIT", Cuota(p + "sbc", "nom_inf_p", null), "moneda", "Art. 29-II Ley del INFONAVIT."),
                F(p + "obrero", "Cuotas del trabajador (se le descuentan)",
                    $"SI({p}minimo = 1; 0; REDONDEAR({p}exc_base * nom_dias * nom_exc_o; 2) + REDONDEAR({p}sbc * nom_dias * nom_din_o; 2) + REDONDEAR({p}sbc * nom_dias * nom_pen_o; 2) + " +
                    $"REDONDEAR({p}sbc * nom_dias * nom_iv_o; 2) + REDONDEAR({p}sbc * nom_dias * nom_cv_o; 2))", "moneda", null),
                F(p + "imss_g", $"IMSS del patrón: {puesto} (todos)", $"REDONDEAR(({p}cf + {p}exc_p + {p}din_p + {p}pen_p + {p}iv_p + {p}rt + {p}guard) * {p}cuantos; 2)", "moneda", null),
                F(p + "ret_g", $"Retiro: {puesto} (todos)", $"REDONDEAR({p}ret * {p}cuantos; 2)", "moneda", null),
                F(p + "cv_g", $"Cesantía y vejez: {puesto} (todos)", $"REDONDEAR({p}cv * {p}cuantos; 2)", "moneda", null),
                F(p + "inf_g", $"INFONAVIT: {puesto} (todos)", $"REDONDEAR({p}inf * {p}cuantos; 2)", "moneda", null),
                F(p + "obrero_g", $"Cuotas de los trabajadores: {puesto} (todos)", $"REDONDEAR({p}obrero * {p}cuantos; 2)", "moneda", null),
            ]);

            Suma("Sueldos", $"{p}sueldo * {p}cuantos");
            Suma("Aguinaldo", $"{p}aguinaldo * {p}cuantos");
            Suma("Prima vacacional", $"{p}prima_vac * {p}cuantos");
            Suma("Horas extra", $"{p}he * {p}cuantos");
            foreach (var o in otras)
            {
                Suma(o.Nombre, $"{p}{o.Tipo} * {p}cuantos");
            }

            porTrabajador.AddRange([
                T(Num(g, "cuantos", 1) > 1 ? $"{puesto} (cada uno de {Num(g, "cuantos", 1)})" : puesto),
                F(p + "r_sd", "Salario diario", $"{p}sd", "moneda", null, sinTotal: true),
                F(p + "r_q", "Sueldo de una quincena (salario diario × 15 días)", $"REDONDEAR({p}sd * 15; 2)", "moneda", null, sinTotal: true),
                F(p + "r_sueldo", "Sueldo del mes (salario diario × días del mes)", $"{p}sueldo", "moneda", "Las dos quincenas del mes."),
                F(p + "r_otras", "(+) Otras percepciones (premios, despensa, horas extra, aguinaldo, prima vacacional)", $"{p}total - {p}sueldo", "moneda",
                    "El detalle está en la hoja Percepciones."),
                F(p + "r_total", "Total de percepciones del mes", $"{p}total", "moneda", null),
                F(p + "r_isr", "(−) ISR que se le retiene", $"{p}isr_ret", "moneda", "Hoja ISR retenido."),
                F(p + "r_obrero", "(−) IMSS que se le descuenta", $"{p}obrero", "moneda", "Hoja IMSS e INFONAVIT."),
                F(p + "r_neto", "Neto que recibe en el mes", $"{p}total - {p}isr_ret - {p}obrero", "moneda", null),
                F(p + "r_neto_q", "Neto por quincena (aprox., la mitad del mes)", $"REDONDEAR(({p}total - {p}isr_ret - {p}obrero) / 2; 2)", "moneda",
                    "El ISR de cada quincena sale con la tarifa quincenal; da casi lo mismo que la mitad del mensual.", sinTotal: true),
                F(p + "r_patron", "(+) Cuotas del patrón: IMSS, retiro, cesantía y vejez, INFONAVIT",
                    $"{p}cf + {p}exc_p + {p}din_p + {p}pen_p + {p}iv_p + {p}rt + {p}guard + {p}ret + {p}cv + {p}inf", "moneda", null),
                F(p + "r_isn", "(+) Impuesto sobre nóminas", $"REDONDEAR({p}total * nom_isn_tasa; 2)", "moneda", null),
                F(p + "r_costo", "Costo de este trabajador para el patrón", $"{p}total + {p}r_patron + {p}r_isn", "moneda",
                    "Percepciones + cuotas del patrón + impuesto sobre nóminas (el ISR y el IMSS del trabajador salen de su sueldo)."),
            ]);
            if (Num(g, "cuantos", 1) > 1)
            {
                porTrabajador.Add(F(p + "r_costo_g", $"Costo de los {Num(g, "cuantos", 1)} de este puesto", $"{p}r_costo * {p}cuantos", "moneda", null));
            }

            isnHoja.Add(F(p + "isn", $"Impuesto sobre nóminas: {puesto}", $"REDONDEAR(REDONDEAR({p}total * nom_isn_tasa; 2) * {p}cuantos; 2)", "moneda", null));
        }

        // La base del ISN por concepto, y el impuesto
        var n = 0;
        var isnTotal = string.Join(" + ", Enumerable.Range(1, grupos.Count).Select(k => $"nom{k}_isn"));
        var bases = new List<RenglonDeCalculo>();
        foreach (var (concepto, partes) in porConcepto)
        {
            bases.Add(F($"nom_base_{++n}", concepto, string.Join(" + ", partes), "moneda", "Grava (ley de hacienda del estado)."));
        }

        isnHoja.InsertRange(1, bases);
        isnHoja.InsertRange(1 + bases.Count, [F("nom_base_isn", "Base del impuesto sobre nóminas", string.Join(" + ", bases.Select(b => b.Id)), "moneda", null), T("Impuesto por grupo")]);
        isnHoja.Add(F("nom_isn", "Impuesto sobre nóminas del mes", isnTotal, "moneda", "Se paga el mes siguiente (ver la ley de hacienda del estado)."));

        string Todos(string sufijo) => string.Join(" + ", Enumerable.Range(1, grupos.Count).Select(k => $"nom{k}_{sufijo}"));
        costo.AddRange([
            F("nom_percepciones", "Sueldos y prestaciones", string.Join(" + ", Enumerable.Range(1, grupos.Count).Select(k => $"REDONDEAR(nom{k}_total * nom{k}_cuantos; 2)")), "moneda", null),
            F("nom_imss_patron", "IMSS (cuotas del patrón)", Todos("imss_g"), "moneda", null),
            F("nom_retiro", "Retiro (SAR)", Todos("ret_g"), "moneda", null),
            F("nom_cesantia", "Cesantía y vejez (patrón)", Todos("cv_g"), "moneda", null),
            F("nom_infonavit", "INFONAVIT", Todos("inf_g"), "moneda", null),
            F("nom_isn_mes", "Impuesto sobre nóminas", "nom_isn", "moneda", null),
            F("nom_costo", "Costo total para el patrón", "nom_percepciones + nom_imss_patron + nom_retiro + nom_cesantia + nom_infonavit + nom_isn_mes", "moneda", null),
            T("Informativo (no es costo del patrón: se descuenta al trabajador)"),
            F("nom_isr", "ISR retenido a los trabajadores", Todos("isr_grupo"), "moneda", "Se entera al SAT a más tardar el 17 del mes siguiente."),
            F("nom_obrero", "Cuotas del IMSS de los trabajadores", Todos("obrero_g"), "moneda", null),
        ]);

        porTrabajador.AddRange([
            T("Todos los trabajadores"),
            F("nom_r_total", "Total de percepciones", "nom_percepciones", "moneda", null),
            F("nom_r_isr", "(−) ISR retenido", "nom_isr", "moneda", null),
            F("nom_r_obrero", "(−) IMSS de los trabajadores", "nom_obrero", "moneda", null),
            F("nom_r_neto", "Neto que reciben todos", "nom_percepciones - nom_isr - nom_obrero", "moneda", null),
            F("nom_r_patron", "(+) Cuotas del patrón", "nom_imss_patron + nom_retiro + nom_cesantia + nom_infonavit", "moneda", null),
            F("nom_r_isn", "(+) Impuesto sobre nóminas", "nom_isn_mes", "moneda", null),
            F("nom_r_costo", "Costo total para el patrón", "nom_costo", "moneda", null),
        ]);

        List<string> meses = [.. Meses];
        var hojas = new List<HojaDeCalculoPedida>
        {
            new(HojaDeDatos, datos),
            new("Percepciones", percepciones, meses, plegada),
            new("ISR retenido", [.. isr, F("nom_isr_total", "ISR retenido del mes (todos)", Todos("isr_grupo"), "moneda", null)], meses, plegada),
            new("IMSS e INFONAVIT", cuotas, meses, plegada),
            new("ISN", isnHoja, meses, plegada),
            new(HojaDeCosto, costo, meses, plegada),
            new(HojaPorTrabajador, porTrabajador, meses, plegada),
        };

        var tablasDeApoyo = new List<TablaDeApoyo>
        {
            Tarifa("tarifa_isr", "Tarifa mensual del ISR (art. 96 LISR, Anexo 8 RMF)", tablas.GetProperty("isr_mensual"), null),
            Tarifa("tarifa_isr_feb", $"Tarifa de febrero ({DateTime.DaysInMonth(anio, 2)} días)", tablas.GetProperty("isr_febrero"),
                "La mensual entre 30.4 por los días de febrero, como la aplica la calculadora. Si cambias la mensual, ajusta esta."),
            Ceav(tablas.GetProperty("ceav"), anio),
            new("tabla_vacaciones", "Días de vacaciones por años de servicio (art. 76 LFT)", ["Años de servicio desde", "Días"],
                [.. new (double, double)[] { (1, 12), (2, 14), (3, 16), (4, 18), (5, 20), (6, 22), (11, 24), (16, 26), (21, 28), (26, 30), (31, 32), (36, 34), (41, 36), (46, 38) }
                    .Select(x => new List<object?> { x.Item1, x.Item2 })], null),
        };

        var resumen = new List<ResultadoDelResumen>
        {
            new("Sueldos y prestaciones (lo que se paga a los trabajadores)", "nom_percepciones", "moneda"),
            new("IMSS (cuotas del patrón)", "nom_imss_patron", "moneda"),
            new("Retiro (SAR)", "nom_retiro", "moneda"),
            new("Cesantía y vejez (patrón)", "nom_cesantia", "moneda"),
            new("INFONAVIT", "nom_infonavit", "moneda"),
            new("Impuesto sobre nóminas", "nom_isn_mes", "moneda"),
            new("ISR que se retiene a los trabajadores (no es costo del patrón)", "nom_isr", "moneda"),
        };
        if (ingresos > 0)
        {
            resumen.Add(new("Costo de la nómina como % de los ingresos", "nom_costo / nom_ingresos", "porcentaje"));
        }

        resumen.Add(new("Costo total para el patrón", "nom_costo", "moneda"));
        var grafica = mesPorMes
            ? new GraficaPedida("columnas", "Costo de la nómina por mes", [], HojaDeCosto, ["nom_percepciones", "nom_imss_patron", "nom_cesantia", "nom_infonavit", "nom_isn_mes"])
            : new GraficaPedida("pastel", "¿En qué se va el costo de la nómina?", resumen.Take(6).Select(x => x.Concepto).ToList(), null, []);
        return new Papel(hojas, tablasDeApoyo, resumen, grafica);
    }

    private static TablaDeApoyo Tarifa(string id, string titulo, JsonElement filas, string? nota) => new(id, titulo,
        ["Límite inferior", "Límite superior", "Cuota fija", "% sobre el excedente"],
        [.. filas.EnumerateArray().Select(f => f.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.Number ? (object?)x.GetDouble() : null).ToList())],
        nota);

    /// <summary>Cuota patronal de cesantía y vejez por SBC (veces la UMA): el límite de cada renglón es el tope del anterior.</summary>
    private static TablaDeApoyo Ceav(JsonElement ceav, int anio)
    {
        var topes = ceav.GetProperty("topes_uma").EnumerateArray().Select(x => x.ValueKind == JsonValueKind.Number ? x.GetDouble() : double.PositiveInfinity).ToList();
        var pct = ceav.GetProperty("patron_pct").EnumerateArray().Select(x => x.GetDouble()).ToList();
        var filas = new List<List<object?>>();
        for (var k = 0; k < pct.Count; k++)
        {
            // el motor toma el primer tope que no rebase (con 0.0049 de holgura por redondeo)
            filas.Add([k == 0 ? 0d : Math.Round(topes[k - 1] + 0.0049001, 7), pct[k] / 100]);
        }

        return new("tabla_ceav", $"Cesantía y vejez, cuota patronal {anio} (transitorio Segundo, DOF 16-12-2020)", ["SBC desde (veces la UMA)", "Cuota patronal"],
            filas, "Si gana el salario mínimo, la cuota es la de la hoja de datos (3.150 %).");
    }

    private static RenglonDeCalculo T(string concepto) => new(null, concepto, null, null, null, null, null);

    private static RenglonDeCalculo V(string id, string concepto, double valor, string formato, string? nota) =>
        new(id, concepto, valor, null, null, formato, nota);

    private static RenglonDeCalculo Vs(string id, string concepto, List<double?> valores, string formato, string? nota) =>
        new(id, concepto, null, null, null, formato, nota, valores);

    private static RenglonDeCalculo F(string id, string concepto, string formula, string formato, string? nota, bool sinTotal = false) =>
        new(id, concepto, null, null, formula, formato, nota, null, sinTotal);

    private static double Num(JsonElement e, string nombre, double siNo) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(nombre, out var x)
            ? x.ValueKind switch
            {
                JsonValueKind.Number => x.GetDouble(),
                JsonValueKind.String when double.TryParse(x.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) => d,
                _ => siNo,
            }
            : siNo;

    private static string? Cad(JsonElement e, string nombre) =>
        e.ValueKind == JsonValueKind.Object && e.TryGetProperty(nombre, out var x) && x.ValueKind == JsonValueKind.String ? x.GetString() : null;
}
