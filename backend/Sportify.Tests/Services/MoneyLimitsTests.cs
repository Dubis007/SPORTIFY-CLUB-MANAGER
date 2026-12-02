using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Sportify.Application.DTOs;
using Sportify.Application.DTOs.Competitions;
using Sportify.Application.DTOs.MembershipPlans;
using Sportify.Application.DTOs.Payments;

namespace Sportify.Tests.Services;

public class MoneyLimitsTests
{
    private static List<string?> Errors(object dto)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(dto, new ValidationContext(dto), results, validateAllProperties: true);
        return results.Select(r => r.ErrorMessage).ToList();
    }

    public static TheoryData<string> Montos => new() { "999.99", "1000000000", "100000000000000000000", "79228162514264337593543950335" };

    [Theory]
    [MemberData(nameof(Montos))]
    public void PagosFueraDeRango_SeRechazan(string texto)
    {
        var monto = decimal.Parse(texto, System.Globalization.CultureInfo.InvariantCulture);

        Assert.Contains(MoneyLimits.PaymentMessage, Errors(new CreatePaymentDto { MontoCOP = monto }));
        Assert.Contains(MoneyLimits.PaymentMessage, Errors(new ManualPaymentDto { UsuarioId = 4, MontoCOP = monto }));
        Assert.Contains(MoneyLimits.PaymentMessage, Errors(new ManualPaymentWithReceiptDto
        {
            MontoCOP = monto,
            Archivo = new FormFile(Stream.Null, 0, 1, "archivo", "recibo.pdf")
        }));
    }

    [Theory]
    [InlineData(1_000)]
    [InlineData(120_000)]
    [InlineData(999_999_999)]
    public void PagosEnRango_SeAceptan(int monto)
    {
        Assert.Empty(Errors(new CreatePaymentDto { MontoCOP = monto }));
        Assert.Empty(Errors(new ManualPaymentDto { UsuarioId = 4, MontoCOP = monto }));
    }

    [Fact]
    public void PlanesYCompetencias_TambienTienenTope()
    {
        Assert.Single(Errors(new SaveMembershipPlanDto { Nombre = "Plan", PrecioCOP = 1_000_000_000m, DuracionDias = 30 }));
        Assert.Empty(Errors(new SaveMembershipPlanDto { Nombre = "Plan", PrecioCOP = 120_000m, DuracionDias = 30 }));
        Assert.Single(Errors(new SaveCompetitionDto { Nombre = "Copa", Ubicacion = "Pista", CostoInscripcionCOP = 1_000_000_000m }));
        Assert.Contains(MoneyLimits.CompetitionCostMessage, Errors(new SaveCompetitionDto { Nombre = "Copa", Ubicacion = "Pista", CostoInscripcionCOP = 0m }));
        Assert.Contains(MoneyLimits.CompetitionCostMessage, Errors(new SaveCompetitionDto { Nombre = "Copa", Ubicacion = "Pista", CostoInscripcionCOP = 999m }));
        Assert.Empty(Errors(new SaveCompetitionDto { Nombre = "Copa", Ubicacion = "Pista", CostoInscripcionCOP = 1_000m }));
    }
}
