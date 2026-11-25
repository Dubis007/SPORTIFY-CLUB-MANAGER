using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.Primitives;
using Moq;
using Sportify.Api.ModelBinding;

namespace Sportify.Tests.Services;

/// <summary>Los montos de un formulario se leen igual en cualquier servidor: el de desarrollo está en es-CO.</summary>
public class FormDecimalBindingTests
{
    private static async Task<DefaultModelBindingContext> BindAsync<T>(string? valor)
    {
        var campos = new Dictionary<string, StringValues>();
        if (valor is not null)
            campos["MontoCOP"] = valor;

        var context = new DefaultModelBindingContext
        {
            ModelMetadata = new EmptyModelMetadataProvider().GetMetadataForType(typeof(T)),
            ModelName = "MontoCOP",
            ModelState = new ModelStateDictionary(),
            ValueProvider = new FormValueProvider(BindingSource.Form, new FormCollection(campos), new CultureInfo("es-CO"))
        };
        await new InvariantDecimalModelBinder().BindModelAsync(context);
        return context;
    }

    [Theory]
    [InlineData("50000", "50000")]
    [InlineData("11666.67", "11666.67")] // Con la cultura del servidor valía 1.166.667
    [InlineData(" 120000.5 ", "120000.5")]
    [InlineData("999999999999.99", "999999999999.99")]
    public async Task ElPuntoSeparaLosCentavos(string texto, string esperado)
    {
        var context = await BindAsync<decimal>(texto);

        Assert.True(context.Result.IsModelSet);
        Assert.Equal(decimal.Parse(esperado, CultureInfo.InvariantCulture), context.Result.Model);
        Assert.Equal(0, context.ModelState.ErrorCount);
    }

    [Theory]
    [InlineData("50.000")] // Separador de miles: antes valía 50.000 en es-CO y 50 en otro servidor
    [InlineData("1.166.667")]
    [InlineData("11666,67")]
    [InlineData("-50000")]
    [InlineData("1e5")]
    [InlineData("50000.555")]
    [InlineData("1000000000000")]
    [InlineData("cincuenta")]
    [InlineData("")]
    public async Task OtroFormatoSeRechazaConUnMensajeClaro(string texto)
    {
        var context = await BindAsync<decimal>(texto);

        Assert.False(context.Result.IsModelSet);
        var error = Assert.Single(context.ModelState["MontoCOP"]!.Errors);
        Assert.Equal(InvariantDecimalModelBinder.FormatErrorMessage, error.ErrorMessage);
    }

    [Fact]
    public async Task SinElCampo_NoLoEnlazaYDecideRequired()
    {
        var context = await BindAsync<decimal>(null);

        Assert.False(context.Result.IsModelSet);
        Assert.True(context.ModelState.IsValid);
    }

    [Fact]
    public async Task VacioEnUnCampoOpcional_EsNulo()
    {
        var context = await BindAsync<decimal?>("");

        Assert.True(context.Result.IsModelSet);
        Assert.Null(context.Result.Model);
    }

    [Theory]
    [InlineData(typeof(decimal), true)]
    [InlineData(typeof(decimal?), true)]
    [InlineData(typeof(int), false)]
    [InlineData(typeof(double), false)]
    [InlineData(typeof(string), false)]
    public void SoloSeUsaParaDecimales(Type tipo, bool esperado)
    {
        var context = new Mock<ModelBinderProviderContext>();
        context.SetupGet(c => c.Metadata).Returns(new EmptyModelMetadataProvider().GetMetadataForType(tipo));

        Assert.Equal(esperado, new InvariantDecimalModelBinderProvider().GetBinder(context.Object) is InvariantDecimalModelBinder);
    }
}
