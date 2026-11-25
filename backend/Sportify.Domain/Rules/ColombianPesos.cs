using System.Globalization;

namespace Sportify.Domain.Rules;

/// <summary>Pesos como se escriben en Colombia, sin depender del idioma del servidor: en el contenedor saldrían "¤120,000".</summary>
public static class ColombianPesos
{
    private static readonly NumberFormatInfo Formato = new() { NumberGroupSeparator = ".", NumberDecimalSeparator = "," };

    public static string Format(decimal monto) => "$" + monto.ToString("N0", Formato);
}
