using Sportify.Domain.Enums;
using Sportify.Domain.Time;

namespace Sportify.Domain.Entities;

public class Pago
{
    public int Id { get; set; }
    public int ClubId { get; set; } = Club.DefaultClubId;
    public int UsuarioId { get; set; }
    public int? MembresiaId { get; set; }
    public int? CompetenciaId { get; set; }
    public TipoPago TipoPago { get; set; } = TipoPago.MENSUALIDAD_TOTAL;
    public string? DescripcionConcepto { get; set; }
    public decimal MontoCOP { get; set; }
    public EstadoPago Estado { get; set; } = EstadoPago.PENDIENTE;
    public DateTime FechaPago { get; set; } = ColombiaClock.Now;
    public DateTime? FechaAprobacion { get; set; }
    public int? AprobadoPorId { get; set; }
    public string? ComentarioRechazo { get; set; }
    public DateTime? EliminadoEn { get; set; } // Borrado logico
    public DateTime CreadoEn { get; set; } = ColombiaClock.Now;
    public DateTime ActualizadoEn { get; set; } = ColombiaClock.Now;

    // Navigation properties
    public virtual Usuario Usuario { get; set; } = null!;
    public virtual Membresia? Membresia { get; set; }
    public virtual Competencia? Competencia { get; set; }
    public virtual Usuario? AprobadoPor { get; set; }
    public virtual ComprobantePago? Comprobante { get; set; }
}
