namespace Sportify.Application.DTOs.Payments;

/// <summary>DTO de respuesta con la información de un pago.</summary>
public class PaymentDto
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public string NombreUsuario { get; set; } = string.Empty;
    public string TipoPago { get; set; } = "MENSUALIDAD_TOTAL";
    public int? MembresiaId { get; set; }
    public int? CompetenciaId { get; set; }
    public string? CompetenciaNombre { get; set; }
    public string? DescripcionConcepto { get; set; }
    public decimal MontoCOP { get; set; }

    /// <summary>Estado del pago: PENDIENTE, APROBADO, RECHAZADO.</summary>
    public string Estado { get; set; } = string.Empty;

    public DateTime FechaPago { get; set; }
    public DateTime? FechaAprobacion { get; set; }
    public string? NombreAprobador { get; set; }
    public string? ComentarioRechazo { get; set; }

    /// <summary>
    /// Indica si el pago tiene un comprobante adjunto. El archivo se consulta con sesión en
    /// <c>GET /api/receipts/{id}/preview</c>; su ruta interna no forma parte del contrato.
    /// </summary>
    public bool TieneComprobante { get; set; }

    /// <summary>Lo que sobró al aprobarlo y quedó como saldo a favor del deportista.</summary>
    public decimal SaldoFavorGeneradoCOP { get; set; }
}
