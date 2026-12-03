using Shouldly;
using Xunit;

namespace AuxiliarContable.Conversaciones;

public class ExcelDelCalculoTests
{
    [Fact]
    public void Una_tabla_con_operaciones_es_calculo()
    {
        // La respuesta real del 30-nov-2026 (retención con tarifa mensual), que salió sin Excel formulado.
        ExcelDelCalculo.EsCalculo("""
            **Sí, hay otra forma.**

            | Concepto | Operación | Importe |
            |---|---|---:|
            | Base gravable del mes | 320.21 × 30 días | 9,606.30 |
            | Excedente | 9,606.30 − 7,168.52 | 2,437.78 |
            """).ShouldBeTrue();

        // Sin columna «Operación», pero con las cuentas en las celdas.
        ExcelDelCalculo.EsCalculo("""
            | Concepto | Importe |
            |---|---:|
            | Salario diario (3,400 ÷ 7) | 485.71 |
            | Aguinaldo (485.71 * 15) | 7,285.65 |
            """).ShouldBeTrue();
    }

    [Fact]
    public void Una_tabla_de_datos_no_es_calculo()
    {
        ExcelDelCalculo.EsCalculo("""
            | Clave | Descripción | Unidad |
            |---|---|---|
            | 50182001 | Ponqués pasteles o biscochos frescos | H87 |
            """).ShouldBeFalse();
        ExcelDelCalculo.EsCalculo("""
            | Periodo | Retención |
            |---|---:|
            | 1 al 15 de noviembre | 81.19 |
            | 2026-11-16 a 2026-11-30 | 81.19 |
            """).ShouldBeFalse();
        ExcelDelCalculo.EsCalculo("La retención es 320.21 × 30 = 9,606.30, sin tabla.").ShouldBeFalse();

        // La respuesta real del 3-dic-2026: medidas de producto, no cuentas.
        ExcelDelCalculo.EsCalculo("""
            | Producto | Clave que propones | ¿Sirve? | Clave recomendada |
            |---|---|---|---|
            | Plafón Cortega 61×61 | 39111521 | No, es de iluminación | 30161602 |
            | Tablaroca 1.22×2.44 RH | 30161503 | Sí | 30161503 o 30161509 |
            """).ShouldBeFalse();
        ExcelDelCalculo.EsCalculo("""
            | Producto | Medida |
            |---|---|
            | Plafón | 61 x 61 cm |
            | Tablaroca | 1.22 × 2.44 m |
            """).ShouldBeFalse();
        ExcelDelCalculo.EsCalculo(null).ShouldBeFalse();
    }
}
