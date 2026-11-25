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

    [EnumDataType(typeof(TipoPago), ErrorMessage = "El tipo de pago no es válido")]
    public TipoPago TipoPago { get; set; } = TipoPago.MENSUALIDAD_TOTAL;

    [MaxLength(300, ErrorMessage = "La descripción del concepto no puede superar los 300 caracteres")]
    public string? DescripcionConcepto { get; set; }

    [Required(ErrorMessage = "El monto es requerido")]
    [Range(MoneyLimits.MinPaymentCOP, MoneyLimits.MaxCOP, ErrorMessage = MoneyLimits.PaymentMessage)]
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

    [EnumDataType(typeof(TipoPago), ErrorMessage = "El tipo de pago no es válido")]
    public TipoPago TipoPago { get; set; } = TipoPago.MENSUALIDAD_TOTAL;

    [MaxLength(300, ErrorMessage = "La descripción del concepto no puede superar los 300 caracteres")]
    public string? DescripcionConcepto { get; set; }

    [Required(ErrorMessage = "El monto es requerido")]
    [Range(MoneyLimits.MinPaymentCOP, MoneyLimits.MaxCOP, ErrorMessage = MoneyLimits.PaymentMessage)]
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

    /// <summary>Membresía a la que va el próximo pago: la más antigua con cuotas sin pagar o, si está al día, la vigente.</summary>
    public int? MembresiaId { get; set; }
    public string EstadoMembresia { get; set; } = string.Empty;
    public DateTime? FechaFinMembresia { get; set; }

    /// <summary>Cuotas de periodos que ya terminaron y que todavía se pagan a tiempo, de todas sus membresías.</summary>
    public int CuotasPorPagar { get; set; }

    /// <summary>Suma de esas cuotas, descontado lo abonado.</summary>
    public decimal PorPagarCOP { get; set; }

    /// <summary>Último día para pagar a tiempo la próxima cuota de <see cref="MembresiaId"/>.</summary>
    public DateTime? FechaLimitePago { get; set; }

    /// <summary>Cuotas vencidas sin pagar de todas sus membresías (el contador automático).</summary>
    public int MesesEnMora { get; set; }

    /// <summary>Suma de las cuotas vencidas, cada una por el valor de la mensualidad, sin impuestos ni recargos.</summary>
    public decimal TotalLiquidadoSinRecargosCOP { get; set; }

    /// <summary>Abonos aprobados que se descuentan de la cuota vencida más antigua.</summary>
    public decimal TotalAbonadoAprobadoCOP { get; set; }
    public decimal DeudaAcumuladaCOP { get; set; }
    public bool AutorizadoEntrenarEnMora { get; set; }

    /// <summary>Valor de la próxima cuota a pagar (la mensualidad completa) en <see cref="MembresiaId"/>.</summary>
    public decimal ValorCuotaCOP { get; set; }

    /// <summary>Lo que falta de esa cuota después de los abonos aprobados: el tope de un abono.</summary>
    public decimal SaldoCuotaCOP { get; set; }

    /// <summary>Lo que sobró de sus pagos y todavía no se ha aplicado a una cuota.</summary>
    public decimal SaldoFavorCOP { get; set; }

    /// <summary>Tiene o tuvo saldo a favor: hay movimientos que consultar aunque ya se haya aplicado todo.</summary>
    public bool TieneMovimientosSaldoFavor { get; set; }

    public List<OverdueMembershipDetailDto> Membresias { get; set; } = [];
}

/// <summary>Mora de una membresía del titular.</summary>
public class OverdueMembershipDetailDto
{
    public int MembresiaId { get; set; }
    public string Plan { get; set; } = string.Empty;
    public string Estado { get; set; } = string.Empty;
    /// <summary>Último día del periodo sin pagar más antiguo.</summary>
    public DateTime FechaFin { get; set; }

    /// <summary>Cuotas de periodos que ya terminaron y que todavía se pagan a tiempo (hasta el día 15 siguiente).</summary>
    public int CuotasPorPagar { get; set; }
    public decimal PorPagarCOP { get; set; }
    public int CuotasVencidas { get; set; }
    public decimal DeudaCOP { get; set; }

    /// <summary>Periodo, valor y fecha límite de la próxima cuota que se paga: la más antigua sin pagar.</summary>
    public DateTime PeriodoDesde { get; set; }
    public DateTime PeriodoHasta { get; set; }
    public DateTime FechaLimitePago { get; set; }
    public decimal ValorCuotaCOP { get; set; }
    public decimal AbonadoCuotaCOP { get; set; }

    /// <summary>Abonos enviados que esperan revisión: no descuentan de la cuota hasta que se aprueban.</summary>
    public decimal AbonosPendientesCOP { get; set; }
    public decimal SaldoCuotaCOP { get; set; }

    /// <summary>Día hasta el que corre la mora: hoy, la cancelación o el inicio de la membresía que la reemplazó.</summary>
    public DateTime FechaCorteMora { get; set; }

    /// <summary>True si la membresía se canceló o la reemplazó otra: su deuda ya no crece.</summary>
    public bool MoraCongelada { get; set; }

    /// <summary>False si está cancelada o reemplazada y ya no debe nada: no tiene sentido pagarle.</summary>
    public bool AdmitePagos { get; set; }
}

public class AuthorizeOverdueTrainingDto
{
    public bool AutorizadoEntrenarEnMora { get; set; }
}
