using System.Collections.Generic;

namespace AuxiliarContable.Entes;

/// <summary>
/// Cómo se trata en impuestos cada parte de lo que se le compra a un ente (Excel «Para claudio»: «cuentas afectadas,
/// conceptos y tratamiento fiscal, respetando consistencia, sustancia económica y entidad»). El tipo sale de la cuenta
/// donde quedó la compra (AnalisisDeProveedores.TipoDeCuenta), es decir, de su sustancia y no del nombre del proveedor.
/// </summary>
public static class TratoFiscal
{
    public sealed record Trato(string Isr, string Iva, string Fundamento);

    private static readonly Dictionary<string, Trato> PorTipo = new()
    {
        ["insumo"] = new(
            "Se deduce como costo de lo vendido conforme vendes, no al comprar.",
            "Su IVA se acredita cuando lo pagas y viene en la factura.",
            "LISR 25-II y 39; LIVA 5"),
        ["gasto"] = new(
            "Se deduce en el año si es indispensable para el negocio, tiene factura y, arriba de $2,000, se pagó con transferencia, cheque o tarjeta.",
            "Su IVA se acredita cuando lo pagas y viene en la factura.",
            "LISR 25-III y 27-I y III; LIVA 5"),
        ["activo_fijo"] = new(
            "No se deduce de golpe: se deprecia cada año con el porcentaje máximo de la ley según el tipo de bien.",
            "Su IVA se acredita completo al pagarlo, aunque el bien se deduzca en varios años.",
            "LISR 25-IV y 31 a 35; LIVA 5"),
        ["financiero"] = new(
            "Los intereses se deducen si el préstamo se usa en el negocio; las comisiones, como gasto.",
            "Las comisiones llevan IVA acreditable; los intereses de bancos, según su factura.",
            "LISR 25-VII y 27; LIVA 5"),
        ["anticipo"] = new(
            "Todavía no se deduce: se deduce cuando recibes el bien o servicio.",
            "Su IVA se acredita al pagar el anticipo, con su factura.",
            "NIF C-5; LIVA 5"),
        ["otro"] = new(
            "Revisar en qué cuenta quedó: así se sabe si es gasto, costo o inversión.",
            "Depende de lo que sea.",
            ""),
    };

    public static Trato De(string tipo, string? nivel69B = null) =>
        nivel69B == "grave"
            ? new("Sin efecto fiscal: el SAT lo declaró en definitiva como empresa que factura operaciones inexistentes.",
                "Su IVA no se acredita.", "CFF 69-B")
            : PorTipo.GetValueOrDefault(tipo) ?? PorTipo["otro"];
}
