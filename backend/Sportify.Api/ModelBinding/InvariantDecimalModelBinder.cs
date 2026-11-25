using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Sportify.Api.ModelBinding;

/// <summary>
/// Lee los decimales de un formulario igual que los del JSON: con punto y sin separador de miles. ASP.NET los leía con la
/// cultura del servidor: en es-CO, «11666.67» valía 1.166.667.
/// </summary>
public sealed partial class InvariantDecimalModelBinder : IModelBinder
{
    public const string FormatErrorMessage =
        "Escribe el valor en pesos sin separador de miles y con punto para los centavos, por ejemplo 50000 o 50000.50.";

    [GeneratedRegex(@"^\d{1,12}(\.\d{1,2})?\z", RegexOptions.CultureInvariant)]
    private static partial Regex MoneyFormat();

    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        var name = bindingContext.ModelName;
        var result = bindingContext.ValueProvider.GetValue(name);
        if (result == ValueProviderResult.None)
            return Task.CompletedTask; // Sin el campo decide [Required], como con el enlazador de ASP.NET

        bindingContext.ModelState.SetModelValue(name, result);

        var text = result.FirstValue?.Trim();
        if (string.IsNullOrEmpty(text))
        {
            if (bindingContext.ModelMetadata.IsReferenceOrNullableType)
                bindingContext.Result = ModelBindingResult.Success(null);
            else
                bindingContext.ModelState.TryAddModelError(name, FormatErrorMessage);
        }
        else if (MoneyFormat().IsMatch(text))
        {
            bindingContext.Result = ModelBindingResult.Success(
                decimal.Parse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture));
        }
        else
        {
            bindingContext.ModelState.TryAddModelError(name, FormatErrorMessage);
        }

        return Task.CompletedTask;
    }
}

public sealed class InvariantDecimalModelBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext context) =>
        context.Metadata.UnderlyingOrModelType == typeof(decimal) ? new InvariantDecimalModelBinder() : null;
}
