namespace Sportify.Application.DTOs;

/// <summary>
/// Topes de los valores en pesos. MariaDB sin modo estricto guarda truncada una cifra que no cabe en decimal(18,2).
/// </summary>
public static class MoneyLimits
{
    public const double MinPaymentCOP = 1_000;
    public const double MaxCOP = 999_999_999;

    public const string PaymentMessage = "El monto debe estar entre $1.000 y $999.999.999 COP";
    public const string CompetitionCostMessage = "El costo de inscripción debe estar entre $1.000 y $999.999.999 COP";
}
