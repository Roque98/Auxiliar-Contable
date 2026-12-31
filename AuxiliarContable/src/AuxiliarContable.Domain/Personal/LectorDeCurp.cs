using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace AuxiliarContable.Personal;

/// <summary>
/// Lo que trae la CURP por sí sola (Excel «Para claudio»: «CURP: se saca la mayor parte de la información»): fecha de
/// nacimiento, sexo y entidad de nacimiento. El dígito 17 distingue el siglo (número: 1900; letra: 2000).
/// </summary>
public static class LectorDeCurp
{
    public sealed record Datos(DateOnly Nacimiento, string Sexo, string Entidad);

    private static readonly Regex Forma = new(@"^[A-Z][AEIOUX][A-Z]{2}(\d{2})(\d{2})(\d{2})([HMX])([A-Z]{2})[B-DF-HJ-NP-TV-Z]{3}([0-9A-Z])\d$",
        RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    private static readonly Dictionary<string, string> Entidades = new()
    {
        ["AS"] = "Aguascalientes", ["BC"] = "Baja California", ["BS"] = "Baja California Sur", ["CC"] = "Campeche",
        ["CL"] = "Coahuila", ["CM"] = "Colima", ["CS"] = "Chiapas", ["CH"] = "Chihuahua", ["DF"] = "Ciudad de México",
        ["DG"] = "Durango", ["GT"] = "Guanajuato", ["GR"] = "Guerrero", ["HG"] = "Hidalgo", ["JC"] = "Jalisco",
        ["MC"] = "Estado de México", ["MN"] = "Michoacán", ["MS"] = "Morelos", ["NT"] = "Nayarit", ["NL"] = "Nuevo León",
        ["OC"] = "Oaxaca", ["PL"] = "Puebla", ["QT"] = "Querétaro", ["QR"] = "Quintana Roo", ["SP"] = "San Luis Potosí",
        ["SL"] = "Sinaloa", ["SR"] = "Sonora", ["TC"] = "Tabasco", ["TS"] = "Tamaulipas", ["TL"] = "Tlaxcala",
        ["VZ"] = "Veracruz", ["YN"] = "Yucatán", ["ZS"] = "Zacatecas", ["NE"] = "Nacido en el extranjero",
    };

    /// <summary>Null si no tiene la forma de una CURP.</summary>
    public static Datos? Leer(string? curp)
    {
        var c = curp?.Trim().ToUpperInvariant() ?? "";
        var m = Forma.Match(c);
        if (!m.Success || !Entidades.TryGetValue(m.Groups[5].Value, out var entidad))
        {
            return null;
        }

        var siglo = char.IsDigit(m.Groups[6].Value[0]) ? 1900 : 2000;
        var anio = siglo + int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        var mes = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
        var dia = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
        if (mes is < 1 or > 12 || dia < 1 || dia > DateTime.DaysInMonth(anio, mes))
        {
            return null;
        }

        var sexo = m.Groups[4].Value switch { "H" => "Hombre", "M" => "Mujer", _ => "No binario" };
        return new Datos(new DateOnly(anio, mes, dia), sexo, entidad);
    }

    public static int Edad(DateOnly nacimiento, DateOnly hoy) =>
        hoy.Year - nacimiento.Year - (hoy < nacimiento.AddYears(hoy.Year - nacimiento.Year) ? 1 : 0);
}
