using System;
using System.Collections.Generic;
using System.Linq;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// El mapa de riesgos del cliente (sin IA): junta en un solo semáforo lo que ya miden las pestañas de «Mi negocio»
/// (liquidez, capacidad de pago, dependencia, moneda, 69-B, cobranza, duplicados, seguros, contratos). Los umbrales son
/// de método del despacho (COSO/ISO no los fijan) y se calibran con la cartera; lo que importa son las 3 a 5 casillas en
/// rojo con su plan, no un tablero de veinte.
/// </summary>
public static class MapaDeRiesgos
{
    public const string Rojo = "rojo";
    public const string Ambar = "ambar";
    public const string Verde = "verde";
    public const string SinDatos = "sin_datos";

    public sealed record Dependencia(decimal Hhi, decimal Principal, string PrincipalNombre);

    public sealed class Entrada
    {
        public bool HayContabilidad { get; init; }
        public decimal Saldo { get; init; }
        public int? DiasDeEfectivo { get; init; }
        public bool HayProyeccion { get; init; }
        public DateOnly? EnRojoNormal { get; init; }
        public DateOnly? EnRojoPresion { get; init; }
        public decimal? UtilidadDeOperacionMensual { get; init; }
        public Dependencia? Clientes { get; init; }
        public Dependencia? Proveedores { get; init; }
        public decimal VentasDelAnio { get; init; }

        /// <summary>Lo que pegaría una subida de 10 % de la moneda más expuesta (negativo = pérdida) y cuál es.</summary>
        public decimal SensibilidadCambiaria { get; init; }

        public string Moneda { get; init; } = "";
        public int Proveedores69BGrave { get; init; }
        public int Proveedores69BAlerta { get; init; }
        public int Clientes69BGrave { get; init; }
        public int Clientes69BAlerta { get; init; }
        public decimal PorCobrar { get; init; }
        public decimal PorCobrarVencido { get; init; }
        public decimal PorPagar { get; init; }
        public decimal PorPagarVencido { get; init; }
        public int PosiblesDuplicados { get; init; }
        public int Seguros { get; init; }
        /// <summary>creciendo, estancado, cayendo, sin_indice o sin_datos (de AnalisisDeVentasReales).</summary>
        public string VentasReales { get; init; } = "";

        public decimal CrecimientoReal { get; init; }
        public decimal CrecimientoNominal { get; init; }
        public int Recurrentes { get; init; }

        /// <summary>% de las ventas del año a gobierno (0 si no le vende).</summary>
        public decimal GobiernoPorcentaje { get; init; }

        public int? GobiernoDias { get; init; }
        public int GobiernoPlazo { get; init; }
        public decimal GobiernoVencido { get; init; }

        /// <summary>Hay catálogo de permisos para su municipio (Morelos) y giro.</summary>
        public bool PermisosCubierto { get; init; }

        public int PermisosVencidos { get; init; }
        public int PermisosPorVencer { get; init; }

        /// <summary>Licencia de funcionamiento u otro permiso del catálogo sin ningún registro.</summary>
        public int PermisosSinRegistro { get; init; }

        public bool AlcoholSinLicencia { get; init; }
        public DateOnly Hoy { get; init; } = DateOnly.FromDateTime(DateTime.Today);
        public decimal RecurrentesAlAnio { get; init; }
    }

    public sealed record Riesgo(string Clave, string Nombre, string Nivel, string Senal, string QueHacer, string Pestana);

    public static List<Riesgo> Armar(Entrada e)
    {
        var r = new List<Riesgo>();

        // F1 Liquidez
        if (!e.HayContabilidad || !e.HayProyeccion)
        {
            r.Add(new("F1", "Liquidez (13 semanas)", SinDatos, "Sin movimientos de caja y bancos para proyectar.", "Sube tus pólizas o estados de cuenta.", "bancos"));
        }
        else if (e.EnRojoNormal is { } rojo)
        {
            r.Add(new("F1", "Liquidez (13 semanas)", Rojo, $"Al ritmo de los últimos tres meses, en la semana del {rojo:dd/MM/yyyy} el dinero ya no alcanza.",
                "Acelera cobros, mueve pagos que se puedan mover y arregla una línea de crédito antes de que urja.", "bancos"));
        }
        else if (e.EnRojoPresion != null || e.DiasDeEfectivo is < 30)
        {
            r.Add(new("F1", "Liquidez (13 semanas)", Ambar,
                e.EnRojoPresion is { } p ? $"Alcanza al ritmo actual, pero si tu cliente principal te comprara la mitad, en la semana del {p:dd/MM/yyyy} ya no."
                                         : $"El dinero alcanza para unos {e.DiasDeEfectivo} días de salidas.",
                "Junta un colchón de al menos un mes de salidas y ten alterno para tu cliente principal.", "bancos"));
        }
        else
        {
            r.Add(new("F1", "Liquidez (13 semanas)", Verde, "Al ritmo de los últimos tres meses, el dinero alcanza las 13 semanas.", "Sigue vigilando cada mes.", "bancos"));
        }

        // F2 Capacidad de pago
        if (e.UtilidadDeOperacionMensual is not { } u)
        {
            r.Add(new("F2", "Capacidad de pago", SinDatos, "Sin estado de resultados del año.", "Contabiliza los meses del año.", "bancos"));
        }
        else if (u <= 0)
        {
            r.Add(new("F2", "Capacidad de pago", Rojo, "Este año la operación no deja utilidad: no hay de dónde pagar un crédito nuevo.",
                "Revisa precios, costos y gastos antes de endeudarte.", "bancos"));
        }
        else
        {
            r.Add(new("F2", "Capacidad de pago", Verde, $"La operación deja unos ${u:N0} al mes; con cobertura de 1.25 aguanta pagos de unos ${u / 1.25m:N0} al mes en total.",
                "Antes de pedir un crédito, pruébalo en Bancos › ¿Cuánto crédito aguantas?", "bancos"));
        }

        // F3 Concentración (clientes y proveedores)
        r.Add(Concentracion("F3a", "Dependencia de clientes", e.Clientes, "clientes", "te compra", "Busca clientes nuevos y no dejes que uno pase del 30 %; pacta plazos por escrito con el principal."));
        r.Add(Concentracion("F3b", "Dependencia de proveedores", e.Proveedores, "proveedores", "te vende", "Ten al menos un proveedor alterno probado para lo que más compras."));

        // F3c Gobierno (solo si le vende)
        if (e.GobiernoPorcentaje > 0)
        {
            var lento = e.GobiernoDias is { } dg && e.GobiernoPlazo > 0 && dg > e.GobiernoPlazo * 2;
            var nivel = e.GobiernoPorcentaje > 50 || (lento && e.GobiernoPorcentaje > AnalisisDeGobierno.PorcentajeQueAlerta) ? Rojo
                : e.GobiernoPorcentaje > AnalisisDeGobierno.PorcentajeQueAlerta || lento || e.GobiernoVencido > 0 ? Ambar : Verde;
            r.Add(new("F3c", "Dependencia de gobierno", nivel,
                $"El {e.GobiernoPorcentaje:N1} % de tus ventas es a gobierno" + (e.GobiernoDias is { } d ? $"; te paga en unos {d} días (la ley marca {e.GobiernoPlazo})" : "")
                + (e.GobiernoVencido > 0 ? $"; debe ${e.GobiernoVencido:N0} con más de 90 días." : "."),
                nivel == Verde ? "—" : "Cobra lo vencido antes de las elecciones de junio de 2027, ten crédito o factoraje listo y suma clientes privados.",
                "clientes"));
        }

        // F4 Tipo de cambio
        if (e.SensibilidadCambiaria >= 0)
        {
            r.Add(new("F4", "Tipo de cambio", Verde, "No hay compras netas en otra moneda que te pegarían si sube.", "—", "bancos"));
        }
        else
        {
            var peso = e.VentasDelAnio > 0 ? -e.SensibilidadCambiaria / e.VentasDelAnio * 100 : 100;
            r.Add(new("F4", "Tipo de cambio", peso > 5 ? Rojo : peso > 1 ? Ambar : Verde,
                $"Si el {e.Moneda} sube 10 %, tu costo sube unos ${-e.SensibilidadCambiaria:N0} ({peso:N1} % de tus ventas del año).",
                "Pásalo al precio, pacta el tipo de cambio con tu proveedor o cúbrete.", "bancos"));
        }

        // F5 Lista 69-B
        var graves = e.Proveedores69BGrave + e.Clientes69BGrave;
        var alertas = e.Proveedores69BAlerta + e.Clientes69BAlerta;
        r.Add(new("F5", "Facturas de empresas en la lista 69-B", graves > 0 ? Rojo : alertas > 0 ? Ambar : Verde,
            graves > 0 ? $"{graves} proveedor(es) o cliente(s) con situación definitiva en el 69-B: sus facturas no sirven para deducir."
            : alertas > 0 ? $"{alertas} proveedor(es) o cliente(s) presuntos en el 69-B." : "Ninguno de tus proveedores o clientes aparece en el 69-B.",
            graves + alertas > 0 ? "Revisa esas operaciones con el despacho; si son reales, junta la evidencia (contratos, entregas, pagos)." : "—", "proveedores"));

        // Cobranza
        var vencido = e.PorCobrar > 0 ? e.PorCobrarVencido / e.PorCobrar * 100 : 0;
        r.Add(new("C1", "Cobranza", vencido > 50 ? Rojo : vencido > 30 ? Ambar : Verde,
            e.PorCobrar > 0 ? $"Te deben ${e.PorCobrar:N0}; el {vencido:N0} % tiene más de 60 días." : "No tienes saldos por cobrar.",
            vencido > 30 ? "Cobra lo viejo primero, pide anticipo o deja de vender a crédito a quien no paga. Lo de más de un año puede prescribir." : "—", "clientes"));

        // Pagos a proveedores atrasados
        var atraso = e.PorPagar > 0 ? e.PorPagarVencido / e.PorPagar * 100 : 0;
        r.Add(new("C2", "Pagos a proveedores", e.PorPagarVencido > e.Saldo && e.PorPagarVencido > 0 ? Rojo : atraso > 30 ? Ambar : Verde,
            e.PorPagar > 0 ? $"Debes ${e.PorPagar:N0} a proveedores; ${e.PorPagarVencido:N0} con más de 60 días." : "No debes a proveedores.",
            atraso > 30 ? "Negocia un calendario con los proveedores más atrasados antes de que te corten el crédito." : "—", "proveedores"));

        // N3b Fraude interno (primera prueba: duplicados)
        r.Add(new("N3b", "Pagos dobles o fraude interno", e.PosiblesDuplicados > 0 ? Ambar : Verde,
            e.PosiblesDuplicados > 0 ? $"{e.PosiblesDuplicados} par(es) de facturas del mismo proveedor e importe a pocos días." : "No vemos facturas repetidas.",
            e.PosiblesDuplicados > 0 ? "Revisa que no se hayan pagado ni deducido dos veces; separa quién autoriza de quién paga." : "—", "proveedores"));

        // N5a Seguros
        r.Add(new("N5a", "Desastre o robo sin seguro", e.Seguros > 0 ? Verde : Ambar,
            e.Seguros > 0 ? $"Pagas {e.Seguros} seguro(s) según tus facturas." : "No vemos facturas de seguros.",
            e.Seguros > 0 ? "Revisa en la carátula que lo asegurado alcance." : "Piensa qué te pasaría con un robo, un incendio o una inundación; cotiza un paquete pyme.", "bancos"));

        // N6b Permisos y clausura
        if (e.PermisosCubierto)
        {
            var alcoholRojo = e.AlcoholSinLicencia && e.Hoy.Month >= 3;
            var nivel = e.PermisosVencidos > 0 || alcoholRojo ? Rojo : e.PermisosPorVencer > 0 || e.PermisosSinRegistro > 0 || e.AlcoholSinLicencia ? Ambar : Verde;
            var partes = new List<string>();
            if (e.PermisosVencidos > 0) { partes.Add($"{e.PermisosVencidos} vencido(s)"); }
            if (e.PermisosPorVencer > 0) { partes.Add($"{e.PermisosPorVencer} por vencer en 60 días"); }
            if (e.PermisosSinRegistro > 0) { partes.Add($"{e.PermisosSinRegistro} sin registrar"); }
            if (e.AlcoholSinLicencia) { partes.Add("compras alcohol y no vemos licencia"); }
            r.Add(new("N6b", "Permisos y clausura", nivel,
                partes.Count == 0 ? "Tus permisos registrados están vigentes." : "Permisos: " + string.Join("; ", partes) + ".",
                nivel == Verde ? "—" : "Renueva lo vencido y sube lo que ya tienes: una clausura de protección civil o de alcoholes puede durar hasta 30 días hábiles.",
                "permisos"));
        }

        // N8 Ventas reales (techo del negocio)
        if (e.VentasReales is AnalisisDeVentasReales.Creciendo or AnalisisDeVentasReales.Estancado or AnalisisDeVentasReales.Cayendo)
        {
            r.Add(new("N8", "Ventas sin inflación", e.VentasReales == AnalisisDeVentasReales.Cayendo ? Rojo : e.VentasReales == AnalisisDeVentasReales.Estancado ? Ambar : Verde,
                $"Últimos doce meses contra los doce anteriores: {e.CrecimientoReal:+0.0;-0.0;0} % sin inflación ({e.CrecimientoNominal:+0.0;-0.0;0} % en pesos).",
                e.VentasReales == AnalisisDeVentasReales.Creciendo ? "—"
                    : "Revisa precios contra la inflación, clientes que dejaron de comprar y competencia; si ya topaste, piensa en otra sucursal, otro formato o un negocio de al lado.",
                "clientes"));
        }

        // Contratos (recurrentes): solo informa; el CFDI no dice si hay contrato firmado
        if (e.Recurrentes > 0)
        {
            r.Add(new("N6d", "Contratos sin papel", Ambar,
                $"Pagas cada mes casi lo mismo a {e.Recurrentes} proveedor(es), unos ${e.RecurrentesAlAnio:N0} al año.",
                "Si no los tienes por escrito, fírmalos: precio, plazo, aumentos y penas.", "proveedores"));
        }

        var orden = new Dictionary<string, int> { [Rojo] = 0, [Ambar] = 1, [Verde] = 2, [SinDatos] = 3 };
        return r.OrderBy(x => orden[x.Nivel]).ToList();
    }

    private static Riesgo Concentracion(string clave, string nombre, Dependencia? d, string pestana, string verbo, string queHacer)
    {
        if (d is null)
        {
            return new(clave, nombre, SinDatos, "Sin operaciones del año para medirla.", "—", pestana);
        }

        var nivel = d.Hhi > AnalisisDeConcentracion.HastaModerada || d.Principal > 50 ? Rojo
            : d.Hhi > AnalisisDeConcentracion.HastaBaja || d.Principal > AnalisisDeConcentracion.PrincipalQueAlerta ? Ambar : Verde;
        return new(clave, nombre, nivel, $"{d.PrincipalNombre} {verbo} el {d.Principal:N1} % (índice HHI {d.Hhi:N0}).", nivel == Verde ? "—" : queHacer, pestana);
    }
}
