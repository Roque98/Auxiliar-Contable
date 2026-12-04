using System.Text.Json;
using AuxiliarContable.IA;
using Shouldly;
using Xunit;

namespace AuxiliarContable.Conversaciones;

/// <summary>Armó el Excel y en el chat solo dijo «listo» (4-dic-2026).</summary>
public class RespuestaSoloEnArchivoTests
{
    private static readonly BloqueDeUsoDeHerramienta Archivo =
        new("a", HerramientasDelAsistente.GenerarArchivo, JsonSerializer.SerializeToElement(new { formato = "excel" }));

    [Theory]
    [InlineData("Listo, respuesta entregada arriba.")]
    [InlineData("Ya te lo envié, todo está en el Excel.")]
    public void Remite_a_lo_que_no_ve_y_se_le_pide_la_respuesta(string texto) =>
        RespuestaSoloEnArchivo.Es(texto, [""], [Archivo]).ShouldBeTrue();

    [Fact]
    public void Si_solo_pidieron_el_archivo_listo_basta() =>
        RespuestaSoloEnArchivo.Es("Listo, abajo está tu Excel con los gastos de octubre.", [], [Archivo]).ShouldBeFalse();

    [Fact]
    public void Con_la_respuesta_ya_escrita_o_sin_archivo_no()
    {
        var larga = new string('x', RespuestaSoloEnArchivo.MinimoVisible);
        RespuestaSoloEnArchivo.Es("Ya te lo di arriba.", [larga], [Archivo]).ShouldBeFalse();
        RespuestaSoloEnArchivo.Es("Sí.", [], []).ShouldBeFalse();
    }
}
