using Sportify.Domain.Time;

namespace Sportify.Domain.Entities;

/// <summary>
/// Registro contable y operativo de un pago de licencia SaaS realizado por un club a la plataforma Sportify.
/// </summary>
public class PagoLicenciaClub
{
    public int Id { get; set; }
    public int ClubId { get; set; }
    public decimal MontoCOP { get; set; }
    public string PlanLicencia { get; set; } = Club.PlanMensual;
    public string PeriodoCubierto { get; set; } = string.Empty;
    public string MetodoPago { get; set; } = "TRANSFERENCIA";
    public string? Referencia { get; set; }
    public DateTime FechaPago { get; set; } = ColombiaClock.Now;
    public DateTime? FechaVencimientoAnterior { get; set; }
    public DateTime NuevaFechaVencimiento { get; set; }
    public string? Observaciones { get; set; }
    public int? RegistradoPorId { get; set; }
    public string RegistradoPorNombre { get; set; } = string.Empty;
    public DateTime CreadoEn { get; set; } = ColombiaClock.Now;

    // Navigation properties
    public virtual Club Club { get; set; } = null!;
    public virtual Usuario? RegistradoPor { get; set; }
}
