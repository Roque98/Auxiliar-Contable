using Shouldly;
using Xunit;

namespace AuxiliarContable.MiNegocio;

/// <summary>
/// Cada cuenta del balance vive en una NIF de la serie C (la principal) y las de la serie D la «también» afectan; la serie
/// E entra por la actividad del cliente.
/// </summary>
public class NormasDelBalanceTests
{
    [Fact]
    public void La_C_es_la_principal_y_las_demas_tambien_aplican()
    {
        void Es(string nif, string nombre, string principal, params string[] tambien)
        {
            var (p, t) = NormasDelBalance.Encuadrar(nif, nombre);
            p.ShouldBe(principal);
            t.ShouldBe(tambien);
        }

        Es("C-3, D-1", "Clientes", "C-3", "D-1");
        Es("D-4", "Impuestos diferidos", "D-4");
        // Por el nombre: arrendamiento (D-5) y partes relacionadas (C-13)
        Es("C-19", "Arrendamiento financiero por pagar a corto plazo partes relacionadas", "C-19", "D-5", "C-13");
        Es("", "Cuenta rara", "");
    }

    [Fact]
    public void La_serie_E_por_actividad()
    {
        NormasDelBalance.PorActividad("603 Personas Morales con Fines no Lucrativos", null, null).ShouldBe(["E-2", "B-16"]);
        NormasDelBalance.PorActividad("601 General de Ley", "Cultivo de jitomate", null).ShouldBe(["E-1"]);
        NormasDelBalance.PorActividad("612", "Comercio al por menor", "ferretería").ShouldBeEmpty();
        NormasDelBalance.PorActividad("601 General de Ley", null, null, "Somos una Asociación Civil SIN fines de lucro que da becas").ShouldBe(["E-2", "B-16"]);
        NormasDelBalance.PorActividad("612", null, null, "Tengo una taquería desde la fundación de mi familia").ShouldBeEmpty();
        NormasDelBalance.DiceQueEsNoLucrativa("Somos donataria autorizada").ShouldBeTrue();
        NormasDelBalance.DiceQueEsNoLucrativa(null).ShouldBeFalse();
    }

    [Fact]
    public void Las_fichas_vienen_embebidas_con_su_sustento()
    {
        NormasDelBalance.Fichas.Count.ShouldBeGreaterThanOrEqualTo(30);
        foreach (var clave in new[] { "A", "B-6", "C-1", "C-4", "C-9", "C-19", "D-4", "D-5", "E-1" })
        {
            var f = NormasDelBalance.Ficha(clave).ShouldNotBeNull();
            f.Nombre.ShouldNotBeNullOrWhiteSpace();
            f.Citas.ShouldNotBeEmpty();
        }
    }

    [Fact]
    public void Orden_de_lectura()
    {
        (NormasDelBalance.Orden("C-3") < NormasDelBalance.Orden("C-19")).ShouldBeTrue();
        (NormasDelBalance.Orden("C-19") < NormasDelBalance.Orden("D-1")).ShouldBeTrue();
    }
}
