using System;
using Shouldly;
using Xunit;

namespace AuxiliarContable.LeyesDelCliente;

/// <summary>Qué leyes subidas por los clientes hay que actualizar a mano.</summary>
public class SituacionDeLaLeyTests
{
    private static readonly DateTime Hoy = new(2026, 12, 2, 0, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("Ley de Ingresos del Municipio de Cuernavaca para el Ejercicio Fiscal 2025", 2025, "por_actualizar")]
    [InlineData("Ley de Ingresos del Municipio de Cuernavaca para el Ejercicio Fiscal 2026", 2026, "al_dia")]
    [InlineData("Ley de ingresos municipal", 2025, "por_actualizar")]
    [InlineData("Reglamento de Protección Civil", 2026, "al_dia")]
    [InlineData("Reglamento de Protección Civil", 2024, "revisar")]
    public void La_de_ingresos_de_un_anio_pasado_se_actualiza_y_lo_viejo_se_revisa(string nombre, int anioDeSubida, string situacion)
    {
        var subida = anioDeSubida == 2024 ? new DateTime(2024, 6, 1, 0, 0, 0, DateTimeKind.Utc) : new DateTime(anioDeSubida, 3, 1, 0, 0, 0, DateTimeKind.Utc);
        LeyesDelClienteAppService.SituacionDeLaLey(nombre, subida, Hoy).Situacion.ShouldBe(situacion);
    }
}
