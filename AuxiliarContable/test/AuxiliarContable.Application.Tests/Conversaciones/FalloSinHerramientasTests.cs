using System.Text.Json;
using AuxiliarContable.IA;
using Shouldly;
using Xunit;

namespace AuxiliarContable.Conversaciones;

/// <summary>El modelo culpa a una herramienta que no pidió.</summary>
public class FalloSinHerramientasTests
{
    [Theory]
    [InlineData("No pude consultar la ley en esta ocasión: las herramientas de búsqueda no respondieron.")]
    [InlineData("Ahora no pude consultar la ley, porque mis herramientas de consulta no respondieron.")]
    [InlineData("La búsqueda de leyes no está disponible por ahora.")]
    public void Lo_detecta_si_no_pidio_herramientas(string texto) => FalloSinHerramientas.Es(texto, []).ShouldBeTrue();

    [Fact]
    public void Si_pidio_herramientas_o_no_lo_dice_no()
    {
        var uso = new BloqueDeUsoDeHerramienta("x", "consultar_leyes", JsonSerializer.SerializeToElement(new { pregunta = "a" }));
        FalloSinHerramientas.Es("No pude consultar la ley: la herramienta no respondió.", [uso]).ShouldBeFalse();
        FalloSinHerramientas.Es("Es deducible lo estrictamente indispensable (LISR art. 27).", []).ShouldBeFalse();
    }
}
