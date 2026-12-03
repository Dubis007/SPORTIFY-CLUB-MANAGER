using Sportify.Domain.Enums;

namespace Sportify.Domain.Entities;

public class Membresia
{
    public int Id { get; set; }
    public int ClubId { get; set; } = Club.DefaultClubId;
    public int UsuarioId { get; set; }
    public int PlanMembresiaId { get; set; }

    /// <summary>Precio del plan pactado al asignar la membresía. Los cambios posteriores al plan solo aplican a nuevas membresías.</summary>
    public decimal? PrecioPactadoCOP { get; set; }

    /// <summary>Duración en días pactada al asignar la membresía. Los cambios posteriores al plan solo aplican a nuevas membresías.</summary>
    public int? DuracionDiasPactada { get; set; }

    public DateTime FechaInicio { get; set; }

    /// <summary>Último día del periodo sin pagar más antiguo. Se paga mes vencido: cada cuota pagada la mueve un periodo.</summary>
    public DateTime FechaFin { get; set; }
    public EstadoMembresia Estado { get; set; } = EstadoMembresia.PENDIENTE;

    /// <summary>Cuándo quedó SUSPENDIDA (cancelada). Desde ese día su mora deja de crecer.</summary>
    public DateTime? FechaCancelacion { get; set; }

    /// <summary>Lo abonado a la cuota sin pagar más antigua; cuando alcanza su valor, la cuota queda cubierta.</summary>
    public decimal AbonadoPeriodoAbiertoCOP { get; set; }

    public DateTime CreadoEn { get; set; } = DateTime.UtcNow;
    public DateTime ActualizadoEn { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public virtual Usuario Usuario { get; set; } = null!;
    public virtual PlanMembresia PlanMembresia { get; set; } = null!;
    public virtual ICollection<Pago> Pagos { get; set; } = new List<Pago>();
}
