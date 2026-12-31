using System.Text;
using Shouldly;
using Xunit;

namespace AuxiliarContable.LibrosContables;

public class CatalogoXmlTests
{
    [Fact]
    public void Lee_las_cuentas_del_anexo_24()
    {
        const string xml = """
            <?xml version="1.0" encoding="UTF-8"?>
            <catalogocuentas:Catalogo xmlns:catalogocuentas="http://www.sat.gob.mx/esquemas/ContabilidadE/1_3/CatalogoCuentas" Version="1.3" RFC="AAA010101AAA" Mes="01" Anio="2027">
              <catalogocuentas:Ctas CodAgrup="102" NumCta="102" Desc="Bancos" Nivel="1" Natur="D"/>
              <catalogocuentas:Ctas CodAgrup="102.01" NumCta="102-001" Desc="Bancos nacionales" SubCtaDe="102" Nivel="2" Natur="D"/>
            </catalogocuentas:Catalogo>
            """;
        var c = LibrosContablesAppService.Leer(Encoding.UTF8.GetBytes(xml.Trim()));
        c.Count.ShouldBe(2);
        c[0].SubCtaDe.ShouldBeNull();
        c[1].SubCtaDe.ShouldBe("102");
        c[1].Nivel.ShouldBe(2);
        c[1].Naturaleza.ShouldBe("D");
    }
}
