using Shouldly;
using Xunit;

namespace AuxiliarContable.Conversaciones;

/// <summary>Piñatas en una dulcería (5-dic-2026): «no revisé el IEPS» y «el artículo me llegó cortado».</summary>
public class PendienteSinConsultarTests
{
    [Theory]
    [InlineData("No revisé el IEPS a alimentos de alta densidad calórica. Confírmalo antes de definir precios.")]
    [InlineData("El artículo me llegó cortado y no vi la lista completa.")]
    [InlineData("Eso no lo verifiqué en la ley.")]
    public void Lo_que_dejo_sin_revisar_se_le_pide_consultar(string texto) =>
        PendienteSinConsultar.Es(texto).ShouldBeTrue();

    [Theory]
    [InlineData("La piñata paga IVA al 16 % (LIVA 1o) y el dulce 0 % (LIVA 2o-A, fracción I, inciso b).")]
    [InlineData("Revisé el IEPS: los dulces con más de 275 kcal por 100 g pagan 8 % (LIEPS 2o, fracción I, inciso J).")]
    public void Una_respuesta_revisada_no_se_toca(string texto) =>
        PendienteSinConsultar.Es(texto).ShouldBeFalse();

    [Fact]
    public void Del_articulo_largo_lee_la_continuacion_si_el_pasaje_repite_el_inicio()
    {
        var texto = "Artículo 2o.-A. " + new string('x', 3500) + " 5. Chicles o gomas de mascar.";
        var parte = HerramientasDelAsistente.ParteQueCoincide(texto, texto[..2000]);
        parte.ShouldNotBeNull();
        parte.ShouldStartWith("[…]");
        parte.ShouldContain("Chicles");
    }

    [Fact]
    public void Articulo_corto_no_lleva_parte_extra() =>
        HerramientasDelAsistente.ParteQueCoincide("Artículo 1o. Corto.", null).ShouldBeNull();
}
