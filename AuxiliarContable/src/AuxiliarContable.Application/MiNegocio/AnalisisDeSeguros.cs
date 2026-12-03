using System;
using System.Collections.Generic;
using System.Linq;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// Los seguros que paga el negocio, de sus CFDI recibidos (sin IA): la clave de producto o servicio del SAT en los grupos
/// 841315 (bienes y negocio) y 841316 (personas y responsabilidad civil) dice el ramo. Del CFDI no sale la suma asegurada
/// ni la vigencia: solo que pagó y cuándo. No hay clave propia para ciber, crédito, rotura de maquinaria ni fianzas; esas
/// suelen venir con la clave genérica 84131500 y quedan como «Otros seguros de bienes y negocio».
/// </summary>
public static class AnalisisDeSeguros
{
    public static readonly IReadOnlyDictionary<string, string> Ramos = new Dictionary<string, string>
    {
        ["84131500"] = "Otros seguros de bienes y negocio",
        ["84131501"] = "Edificio o contenidos (daños, incendio)",
        ["84131502"] = "Casa habitación o arrendatario",
        ["84131503"] = "Automóviles o camiones",
        ["84131504"] = "Carga (mercancía en tránsito)",
        ["84131505"] = "Marítimo",
        ["84131507"] = "Interrupción del negocio (pérdida de utilidades)",
        ["84131508"] = "Dinero y valores en tránsito",
        ["84131509"] = "Obra o proyecto",
        ["84131510"] = "Todo riesgo contratista",
        ["84131511"] = "Deterioro de valores",
        ["84131512"] = "Equipo electrónico",
        ["84131513"] = "Montaje o levantamientos",
        ["84131514"] = "Fidelidad (desfalco de empleados)",
        ["84131515"] = "Joyeros",
        ["84131516"] = "Responsabilidad civil profesional",
        ["84131517"] = "Viaje",
        ["84131601"] = "Vida",
        ["84131602"] = "Gastos médicos",
        ["84131603"] = "Accidentes personales",
        ["84131604"] = "Invalidez",
        ["84131605"] = "Accidentes de trabajo",
        ["84131606"] = "Desempleo",
        ["84131607"] = "Responsabilidad civil",
    };

    public static bool EsSeguro(string clave) => clave.StartsWith("841315", StringComparison.Ordinal) || clave.StartsWith("841316", StringComparison.Ordinal);

    public static string Ramo(string clave) => Ramos.TryGetValue(clave, out var r) ? r
        : clave.StartsWith("841316", StringComparison.Ordinal) ? "Otros seguros de personas" : "Otros seguros de bienes y negocio";

    public sealed record Renglon(string Clave, string EmisorRfc, string EmisorNombre, DateOnly Fecha, string Uuid, decimal Importe);

    public sealed record Seguro(string Ramo, string Aseguradora, decimal Pagado, int Facturas, DateOnly UltimoPago);

    public static List<Seguro> Calcular(IEnumerable<Renglon> renglones) => renglones.Where(r => EsSeguro(r.Clave) && r.Importe > 0)
        .GroupBy(r => (Ramo(r.Clave), r.EmisorRfc))
        .Select(g => new Seguro(g.Key.Item1, g.Select(r => r.EmisorNombre).FirstOrDefault(n => n.Length > 0) ?? g.Key.EmisorRfc,
            Math.Round(g.Sum(r => r.Importe), 2), g.Select(r => r.Uuid).Distinct().Count(), g.Max(r => r.Fecha)))
        .OrderByDescending(s => s.Pagado).ToList();
}
