using Sportify.Domain.Time;

namespace Sportify.Domain.Entities;

/// <summary>
/// Liquidación mensual de cobro auditada por Contaduría/Administración según las asistencias efectivas (PRESENTE + TARDE).
/// </summary>
public class LiquidacionMensual
{
    public int Id { get; set; }
    public int ClubId { get; set; } = Club.DefaultClubId;
    public int UsuarioId { get; set; }
    public int? MembresiaId { get; set; }
    public int Anio { get; set; }
    public int Mes { get; set; }
    public int DiasAsistidos { get; set; } // Solo PRESENTE + TARDE
    public decimal PrecioBasePlanCOP { get; set; }
    public string TipoLiquidacion { get; set; } = "COMPLETO"; // COMPLETO | MITAD | CASO_ESPECIAL
    public decimal MontoLiquidadoCOP { get; set; }
    public string? Observacion { get; set; }
    public int? LiquidadoPorId { get; set; }
    public DateTime FechaLiquidacion { get; set; } = ColombiaClock.Now;

    public virtual Usuario Usuario { get; set; } = null!;
    public virtual Membresia? Membresia { get; set; }
}
