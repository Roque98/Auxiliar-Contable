using AuxiliarContable.Normativa.Dof;
using Shouldly;
using Xunit;

namespace AuxiliarContable.Normativa;

public class ClasificadorDelDofTests
{
    [Theory]
    [InlineData("SECRETARIA DE HACIENDA Y CREDITO PUBLICO", "Resolución Miscelánea Fiscal para 2027 y sus anexos 3, 4, 5, 6, 7, 8, 15 y 25.", "fiscal", 3, "RMF")]
    [InlineData("SECRETARIA DE HACIENDA Y CREDITO PUBLICO", "Anexo 1 de la Resolución Miscelánea Fiscal para 2027, publicada el 29 de diciembre de 2026 en edición vespertina.", "fiscal", 3, "RMF")]
    [InlineData("PRESIDENCIA DE LA REPUBLICA", "Decreto por el que se reforman diversas disposiciones de la Ley del Impuesto sobre la Renta.", "fiscal", 3, "LISR")]
    [InlineData("SECRETARIA DE HACIENDA Y CREDITO PUBLICO", "Reglas Generales de Comercio Exterior para 2027 y sus Anexos 13 y 22.", "comercio exterior", 2, "RGCE")]
    [InlineData("SECRETARIA DEL TRABAJO Y PREVISION SOCIAL", "Acuerdo que modifica las disposiciones para el registro de personas que presten servicios especializados u obras especializadas", "laboral y seguridad social", 2, "REPSE")]
    [InlineData("SECRETARIA DEL TRABAJO Y PREVISION SOCIAL", "Acuerdo por el que se modifica la Disposición Quinta de las Disposiciones de carácter general que determinan los procedimientos relativos al cálculo del ingreso neto de las personas trabajadoras de plataformas digitales", "laboral y seguridad social", 2, "LFT")]
    public void Clasifica_lo_que_importa(string org, string titulo, string materia, int relevancia, string ley)
    {
        var c = ClasificadorDelDof.Clasificar(org, titulo);
        c.Materia.ShouldBe(materia);
        c.Relevancia.ShouldBe(relevancia);
        c.Leyes.ShouldContain(ley);
    }

    [Theory]
    [InlineData("SECRETARIA DE GOBERNACION", "Aviso por el que se da a conocer el extracto de la solicitud de registro constitutivo como asociación religiosa")]
    [InlineData("", "COMISION FEDERAL DE ELECTRICIDAD - REF:584027")]
    [InlineData("SECRETARIA DE EDUCACION PUBLICA", "Acuerdo número 11/12/26 por el que se emiten las Reglas de Operación del Programa de Cultura Física y Deporte")]
    public void Descarta_el_ruido(string org, string titulo)
    {
        ClasificadorDelDof.Clasificar(org, titulo).Relevancia.ShouldBe(0);
    }

    [Fact]
    public void Tipo_de_cambio_es_contexto()
    {
        var c = ClasificadorDelDof.Clasificar("BANCO DE MEXICO", "Tipo de cambio para solventar obligaciones denominadas en moneda extranjera pagaderas en la República Mexicana.");
        c.Relevancia.ShouldBe(1);
        c.Materia.ShouldBe("indicadores");
    }

    [Fact]
    public void Una_reforma_que_expide_otra_ley_queda_de_contexto()
    {
        var c = ClasificadorDelDof.Clasificar("PRESIDENCIA DE LA REPUBLICA", "Decreto por el que se expide la Ley General de Protección Ecológica y Justicia Ambiental, y se abroga la Ley General del Equilibrio Ecológico");
        c.Relevancia.ShouldBe(1);
        c.Accion.ShouldBe("abroga");
    }
}
