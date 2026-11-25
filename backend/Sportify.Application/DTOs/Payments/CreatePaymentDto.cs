using System.ComponentModel.DataAnnotations;
using Sportify.Domain.Enums;

namespace Sportify.Application.DTOs.Payments;

/// <summary>DTO para registrar un nuevo pago en el sistema (Mensualidad total, Abono parcial, Competencia u Otro).</summary>
public class CreatePaymentDto
{
    public int? MembresiaId { get; set; }

    public int? CompetenciaId { get; set; }

    public TipoPago TipoPago { get; set; } = TipoPago.MENSUALIDAD_TOTAL;

    public string? DescripcionConcepto { get; set; }

    [Required(ErrorMessage = "El monto es requerido")]
    [Range(MoneyLimits.MinPaymentCOP, MoneyLimits.MaxCOP, ErrorMessage = MoneyLimits.PaymentMessage)]
    public decimal MontoCOP { get; set; }
}
