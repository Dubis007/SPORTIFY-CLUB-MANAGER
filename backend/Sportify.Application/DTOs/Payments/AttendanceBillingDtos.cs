using System.ComponentModel.DataAnnotations;

namespace Sportify.Application.DTOs.Payments;

public class AttendanceBillingAuditItemDto
{
    public int UsuarioId { get; set; }
    public string NombreCompleto { get; set; } = string.Empty;
    public string TipoDocumento { get; set; } = "CC";
    public string NumeroDocumento { get; set; } = string.Empty;
    public string Modalidad { get; set; } = "ESCUELA";
    public string? Categoria { get; set; }
    public int? MembresiaId { get; set; }
    public string PlanNombre { get; set; } = string.Empty;
    public decimal PrecioBasePlanCOP { get; set; }
    public int Anio { get; set; }
    public int Mes { get; set; }
    public int AsistenciasEfectivas { get; set; } // PRESENTE + TARDE
    public int TotalPresente { get; set; }
    public int TotalTarde { get; set; }
    public int TotalAusente { get; set; }
    public int TotalExcusa { get; set; }
    public string TipoLiquidacionSugerida { get; set; } = "MITAD"; // >=16 COMPLETO, <=15 MITAD
    public decimal MontoSugeridoCOP { get; set; }
    public decimal MontoCasoEspecialSugeridoCOP { get; set; } // (PrecioPlan / 30) * DiasAsistidos
    public int? LiquidacionGuardadaId { get; set; }
    public string EstadoLiquidacionActual { get; set; } = "SUGERIDA"; // SUGERIDA | LIQUIDADA
    public string TipoLiquidacionAplicada { get; set; } = "MITAD";
    public decimal MontoFinalCobrarCOP { get; set; }
    public string? ObservacionLiquidacion { get; set; }
    public DateTime? FechaLiquidacion { get; set; }
}

public class SettleMonthlyAttendanceDto
{
    [Required]
    [Range(1, int.MaxValue)]
    public int UsuarioId { get; set; }

    [Range(2020, 2100, ErrorMessage = "El año debe estar entre 2020 y 2100.")]
    public int Anio { get; set; }

    [Range(1, 12, ErrorMessage = "El mes debe estar entre 1 y 12.")]
    public int Mes { get; set; }

    /// <summary>Tipo de liquidación: "COMPLETO", "MITAD" o "CASO_ESPECIAL" (o "AUTOMATICO" para aplicar regla >=16 / <=15).</summary>
    [Required]
    public string TipoLiquidacion { get; set; } = "AUTOMATICO";

    /// <summary>Observación obligatoria cuando TipoLiquidacion es "CASO_ESPECIAL".</summary>
    [MaxLength(500, ErrorMessage = "La observación no puede superar los 500 caracteres")]
    public string? Observacion { get; set; }
}
