using Shouldly;
using Xunit;

namespace AuxiliarContable.Conversaciones;

public class NombreDeLaRespuestaTests
{
    [Theory]
    [InlineData("¿Qué clientes tengo?", "Qué clientes tengo")]
    [InlineData("Hola, me puedes calcular la retención de noviembre?", "Calcular la retención de noviembre")]
    [InlineData("Oye por favor dime el ISR del aguinaldo de 15 días con sueldo de 320.21. Gracias", "Dime el ISR del aguinaldo de 15 días con sueldo de 320.21")]
    [InlineData("si una persona gana 320.21 brutos y se le paga de manera semanal, pero cada semana se le paga los dias trabajados",
        "Si una persona gana 320.21 brutos y se le paga de manera semanal")]
    public void Sale_de_la_pregunta(string pregunta, string nombre) =>
        NombreDeLaRespuesta.DeLaPregunta(pregunta).ShouldBe(nombre);

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    [InlineData("¿?")]
    public void Sin_pregunta_no_hay_nombre(string? pregunta) => NombreDeLaRespuesta.DeLaPregunta(pregunta).ShouldBeNull();
}
