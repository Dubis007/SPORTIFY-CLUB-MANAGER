using Sportify.Domain.Time;

namespace Sportify.Domain.Entities;

/// <summary>
/// Organización deportiva suscrita al servicio SaaS de Sportify Club Manager.
/// Aísla usuarios, sedes (ESCUELA, CLUB y sedes adicionales), planes, membresías, pagos, entrenamientos,
/// competencias y auditoría, permitiendo activar o suspender en cascada todo el club según su licencia.
/// </summary>
public class Club
{
    public const int DefaultClubId = 1;

    public const string EstadoActivo = "ACTIVO";
    public const string EstadoSuspendidoPago = "SUSPENDIDO_PAGO";
    public const string EstadoInactivo = "INACTIVO";

    public const string PlanMensual = "MENSUAL";
    public const string PlanSemestral = "SEMESTRAL";
    public const string PlanAnual = "ANUAL";

    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Codigo { get; set; } = string.Empty;
    public string? Nit { get; set; }
    public string? CorreoContacto { get; set; }
    public string? TelefonoContacto { get; set; }
    public string Ciudad { get; set; } = "Bogotá";

    public string PlanLicencia { get; set; } = PlanMensual;
    public decimal ValorLicenciaCOP { get; set; } = 180_000m;
    public string EstadoLicencia { get; set; } = EstadoActivo;
    public bool Activo { get; set; } = true;

    public DateTime FechaInicioLicencia { get; set; } = ColombiaClock.Today;
    public DateTime FechaVencimientoLicencia { get; set; } = ColombiaClock.Today.AddMonths(1);
    public int DiasGracia { get; set; } = 5;
    public string? MotivoSuspension { get; set; }

    public DateTime CreadoEn { get; set; } = ColombiaClock.Now;
    public DateTime ActualizadoEn { get; set; } = ColombiaClock.Now;

    /// <summary>
    /// Un club está operativo solo cuando permanece activo y su licencia no fue suspendida ni inactivada.
    /// </summary>
    public bool EstaOperativo =>
        Activo && string.Equals(EstadoLicencia, EstadoActivo, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Evalúa la salud comercial de la suscripción frente a una fecha de referencia en Colombia.
    /// </summary>
    public string EvaluarEstadoComercial(DateTime hoyColombia)
    {
        if (!EstaOperativo)
            return string.IsNullOrWhiteSpace(EstadoLicencia) ? EstadoSuspendidoPago : EstadoLicencia.ToUpperInvariant();

        var corte = FechaVencimientoLicencia.Date;
        var hoy = hoyColombia.Date;
        var limiteGracia = corte.AddDays(Math.Max(0, DiasGracia));

        if (hoy > limiteGracia)
            return "MORA_VENCIDA";

        if (hoy > corte)
            return "EN_PERIODO_GRACIA";

        if ((corte - hoy).TotalDays <= 7)
            return "POR_VENCER";

        return EstadoActivo;
    }

    // Navigation properties
    public virtual ICollection<Usuario> Usuarios { get; set; } = new List<Usuario>();
    public virtual ICollection<Sede> Sedes { get; set; } = new List<Sede>();
    public virtual ICollection<PlanMembresia> PlanesMembresia { get; set; } = new List<PlanMembresia>();
    public virtual ICollection<PagoLicenciaClub> PagosLicencia { get; set; } = new List<PagoLicenciaClub>();
}
