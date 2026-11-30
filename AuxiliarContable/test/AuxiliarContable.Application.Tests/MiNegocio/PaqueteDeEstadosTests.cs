using System.Linq;
using System.Text;
using AuxiliarContable.Concentrado;
using AuxiliarContable.Exportaciones;
using Shouldly;
using Xunit;

namespace AuxiliarContable.MiNegocio;

/// <summary>El paquete para entregar: los cuatro estados en hojas aparte, las notas con lo escrito y lo que falta marcado.</summary>
public class PaqueteDeEstadosTests
{
    [Fact]
    public void Cuatro_estados_y_notas_en_pdf_y_word()
    {
        var caja = new RubroContableDto { Clave = "101", Nombre = "Caja y bancos", Saldo = 9000, SaldoAnterior = 5000 };
        var b = new BalanceGeneralDto
        {
            Anio = 2026, Mes = 12, HayContabilidad = true, HayAnterior = true, Anterior = "31/12/2025",
            Activo = 9000, Pasivo = 0, Capital = 9000, ActivoAnterior = 5000, PasivoAnterior = 0, CapitalAnterior = 5000,
            Secciones =
            [
                new SeccionDelBalanceDto
                {
                    Clave = "activo", Nombre = "Activo", Total = 9000, TotalAnterior = 5000, Rubros = [caja],
                    Grupos = [new GrupoDelBalanceDto { Nombre = "Activo a corto plazo", Total = 9000, TotalAnterior = 5000, Normas = [new NormaDelBalanceDto { Clave = "C-1", Nombre = "Efectivo", Saldo = 9000, Rubros = [caja] }] }],
                },
                new SeccionDelBalanceDto { Clave = "pasivo", Nombre = "Pasivo" },
                new SeccionDelBalanceDto
                {
                    Clave = "capital", Nombre = "Capital contable", Total = 9000, TotalAnterior = 5000,
                    Rubros = [new RubroContableDto { Clave = "301", Nombre = "Capital social", Saldo = 5000, SaldoAnterior = 5000 }, new RubroContableDto { Clave = "rde", Nombre = "Resultado del ejercicio", Saldo = 4000 }],
                },
            ],
        };
        var e = new EstadoDeResultadosDto { Anio = 2026, Mes = 12, Renglones = [new RenglonDeResultadosDto { Clave = "neta", Nombre = "Utilidad neta", Nivel = true, Acumulado = 4000 }] };
        var f = new FlujosDeEfectivoDto { Anio = 2026, Mes = 12, Desde = "2026-01", EfectivoAlInicio = 5000, IncrementoNeto = 4000, EfectivoAlFinal = 9000,
            Actividades = [new ActividadDeFlujoDto { Clave = "operacion", Nombre = "Actividades de operación", Total = 4000, Conceptos = [new ConceptoDelEstadoDeFlujosDto { Nombre = "Cobros a clientes", Importe = 4000 }] }] };
        var k = new CambiosEnElCapitalDto
        {
            Columnas = [new ColumnaDeCapitalDto { Nombre = "Capital social" }, new ColumnaDeCapitalDto { Nombre = "Prima" }, new ColumnaDeCapitalDto { Nombre = "Resultados acumulados" }],
            Renglones =
            [
                new RenglonDeCapitalDto { Clave = "inicial", Nombre = "Saldos al inicio", Nivel = true, Importes = [5000, 0, 0], Total = 5000 },
                new RenglonDeCapitalDto { Clave = "utilidad", Nombre = "Utilidad neta", Importes = [0, 0, 4000], Total = 4000 },
                new RenglonDeCapitalDto { Clave = "final", Nombre = "Saldos al final", Nivel = true, Importes = [5000, 0, 4000], Total = 9000 },
            ],
        };
        var n = NotasDeLosEstados.Armar(b, e, f, k, [new NotasDeLosEstados.TextoGuardado("actividad", 2026, "Comercio de abarrotes desde 2019.")]);

        var texto = PaqueteDeEstados.Texto("Abarrotes de prueba", b, e, f, k, n);
        texto.Split('\n').Count(l => l == "[[salto]]").ShouldBe(5);                   // portada y cada estado en su hoja
        texto.ShouldContain("| Caja y bancos | $9,000.00 | $5,000.00 |");
        texto.ShouldContain("| Total del activo | $9,000.00 | $5,000.00 |");
        texto.ShouldContain("| Concepto | Capital social | Resultados acumulados | Total |"); // la prima no se movió
        texto.ShouldContain("Comercio de abarrotes desde 2019.");
        texto.ShouldContain($"- {PaqueteDeEstados.MarcaPorCompletar} La fecha en que se autorizó");
        texto.ShouldContain($"faltan {n.Faltan} puntos");

        var pdf = ArchivoDesdeTexto.Generar(FormatoDeArchivo.Pdf, "Estados", texto, maxCaracteres: PaqueteDeEstados.MaxCaracteres);
        Encoding.ASCII.GetString(pdf.Contenido, 0, 4).ShouldBe("%PDF");
        var word = ArchivoDesdeTexto.Generar(FormatoDeArchivo.Word, "Estados", texto, maxCaracteres: PaqueteDeEstados.MaxCaracteres);
        (word.Nombre, word.Contenido[0], word.Contenido[1]).ShouldBe(("Estados.docx", (byte)'P', (byte)'K'));
    }
}
