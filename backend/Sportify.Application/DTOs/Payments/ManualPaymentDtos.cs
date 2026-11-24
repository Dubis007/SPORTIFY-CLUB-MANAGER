using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Sportify.Domain.Enums;

namespace Sportify.Application.DTOs.Payments;

public class ManualPaymentDto
{
    [Required(ErrorMessage = "El usuario es requerido")]
    [Range(1, int.MaxValue, ErrorMessage = "El identificador de usuario no es válido")]
    public int UsuarioId { get; set; }

    public int? MembresiaId { get; set; }

    public int? CompetenciaId { get; set; }

    public TipoPago TipoPago { get; set; } = TipoPago.MENSUALIDAD_TOTAL;

    public string? DescripcionConcepto { get; set; }

    [Required(ErrorMessage = "El monto es requerido")]
    [Range(1000, double.MaxValue, ErrorMessage = "El monto mínimo es de $1.000 COP")]
    public decimal MontoCOP { get; set; }
}

public class ManualPaymentWithReceiptDto
{
    /// <summary>
    /// Titular del pago. Solo lo envía el personal (ADMIN o CONTADOR), y el controlador exige que sea válido.
    /// Para un MIEMBRO se toma de la sesión, así que puede omitirlo (antes un [Range] lo rechazaba con 400 antes
    /// de llegar al controlador).
    /// </summary>
    public int UsuarioId { get; set; }

    public int? MembresiaId { get; set; }

    public int? CompetenciaId { get; set; }

    public TipoPago TipoPago { get; set; } = TipoPago.MENSUALIDAD_TOTAL;

    public string? DescripcionConcepto { get; set; }

    [Required(ErrorMessage = "El monto es requerido")]
    [Range(1000, double.MaxValue, ErrorMessage = "El monto mínimo es de $1.000 COP")]
    public decimal MontoCOP { get; set; }

    [Required(ErrorMessage = "El archivo de comprobante es obligatorio")]
    public IFormFile Archivo { get; set; } = null!;
}

public class PaymentMemberOptionDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Apellido { get; set; } = string.Empty;
}

public class PaymentMembershipOptionDto
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public EstadoMembresia Estado { get; set; }
    public string? Plan { get; set; }
    public DateTime FechaInicio { get; set; }
    public DateTime FechaFin { get; set; }
}

public class PaymentOptionsDto
{
    public IEnumerable<PaymentMemberOptionDto> Members { get; set; } = [];
    public IEnumerable<PaymentMembershipOptionDto> Memberships { get; set; } = [];
}

public class PaymentReceiptResponseDto
{
    public string Message { get; set; } = string.Empty;
}

/// <summary>DTO de Cartera en Mora (Deudas acumulables sin recargos ni impuestos y autorización para seguir entrenando).</summary>
public class OverduePortfolioItemDto
{
    public int UsuarioId { get; set; }
    public string NombreCompleto { get; set; } = string.Empty;
    public string TipoDocumento { get; set; } = "CC";
    public string NumeroDocumento { get; set; } = string.Empty;
    public string Modalidad { get; set; } = "ESCUELA";
    public string? Categoria { get; set; }
    public int? MembresiaId { get; set; }
    public string EstadoMembresia { get; set; } = string.Empty;
    public DateTime? FechaFinMembresia { get; set; }
    public int MesesEnMora { get; set; }
    public decimal TotalLiquidadoSinRecargosCOP { get; set; }
    public decimal TotalAbonadoAprobadoCOP { get; set; }
    public decimal DeudaAcumuladaCOP { get; set; }
    public bool AutorizadoEntrenarEnMora { get; set; }
}

public class AuthorizeOverdueTrainingDto
{
    public bool AutorizadoEntrenarEnMora { get; set; }
}
