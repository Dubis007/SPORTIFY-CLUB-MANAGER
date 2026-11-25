using System.Globalization;
using Sportify.Domain.Rules;

namespace Sportify.Tests.Services;

public class ColombianPesosTests
{
    [Theory]
    [InlineData("es-CO")]
    [InlineData("en-US")]
    // El contenedor de Linux no tiene idioma configurado
    [InlineData("")]
    public void SalenIgualEnCualquierServidor(string idioma)
    {
        var anterior = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo(idioma);
        try
        {
            Assert.Equal("$0", ColombianPesos.Format(0m));
            Assert.Equal("$50.000", ColombianPesos.Format(50_000m));
            Assert.Equal("$1.166.667", ColombianPesos.Format(1_166_667m));
            Assert.Equal("$999.999.999", ColombianPesos.Format(999_999_999m));
        }
        finally
        {
            CultureInfo.CurrentCulture = anterior;
        }
    }
}
