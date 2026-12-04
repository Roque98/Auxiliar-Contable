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

    [Fact]
    public void Archivo_y_solo_listo_se_le_pide_la_respuesta() =>
        RespuestaSoloEnArchivo.Es("Listo, respuesta entregada arriba.", [""], [Archivo]).ShouldBeTrue();

    [Fact]
    public void Con_la_respuesta_ya_escrita_o_sin_archivo_no()
    {
        var larga = new string('x', RespuestaSoloEnArchivo.MinimoVisible);
        RespuestaSoloEnArchivo.Es("Listo, abajo está el Excel.", [larga], [Archivo]).ShouldBeFalse();
        RespuestaSoloEnArchivo.Es("Sí.", [], []).ShouldBeFalse();
    }
}
