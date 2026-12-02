namespace Sportify.Application.DTOs.Dashboard;

/// <summary>Métricas del dashboard de administración, calculadas en servidor.</summary>
public class DashboardStatsDto
{
    public int UsuariosActivos { get; set; }
    public int MembresiasActivas { get; set; }

    /// <summary>Deportistas activos con una membresía vigente y sin cuotas vencidas.</summary>
    public int MiembrosAlDia { get; set; }

    /// <summary>Total de usuarios activos con rol deportivo MIEMBRO.</summary>
    public int TotalMiembrosDeportivos { get; set; }

    /// <summary>Porcentaje de miembros deportivos con membresía al día (0% cuando TotalMiembrosDeportivos == 0, evitando división 0/0).</summary>
    public decimal TasaMembresiasAlDiaPct { get; set; }

    /// <summary>Suma de pagos APROBADO cuya FechaPago cae en el mes actual (hora de Colombia).</summary>
    public decimal IngresosMesCOP { get; set; }

    /// <summary>Suma acumulada de pagos APROBADO en la ventana móvil de los últimos 12 meses.</summary>
    public decimal IngresosAnualesCOP { get; set; }

    public int PagosPendientes { get; set; }

    /// <summary>Últimos 6 meses (incluido el actual), en orden cronológico; meses sin pagos en 0.</summary>
    public List<IngresoMensualDto> IngresosPorMes { get; set; } = [];

    /// <summary>Últimos 12 meses (incluido el actual), en orden cronológico; meses sin pagos en 0 (VID1-RF-008 / VID2-RF-010).</summary>
    public List<IngresoMensualDto> IngresosUltimos12Meses { get; set; } = [];

    /// <summary>Un elemento por cada valor de EstadoMembresia.</summary>
    public List<MembresiasPorEstadoDto> MembresiasPorEstado { get; set; } = [];

    /// <summary>Últimos 6 meses (incluido el actual), en orden cronológico; meses sin registros en 0.</summary>
    public List<UsuariosMensualDto> NuevosUsuariosPorMes { get; set; } = [];

    /// <summary>Alertas operativas accionables para retención y cobranza (VID1-RF-008 / VID2-RF-010).</summary>
    public DashboardAlertsDto AlertasAccionables { get; set; } = new();

    public DateTime GeneradoEn { get; set; }
}

public class IngresoMensualDto
{
    public int Anio { get; set; }
    public int Mes { get; set; }
    public decimal TotalCOP { get; set; }
}

public class MembresiasPorEstadoDto
{
    public string Estado { get; set; } = string.Empty;
    public int Cantidad { get; set; }
}

public class UsuariosMensualDto
{
    public int Anio { get; set; }
    public int Mes { get; set; }
    public int Cantidad { get; set; }
}

public class DashboardAlertsDto
{
    /// <summary>Miembros activos sin registro de asistencia presente en los últimos 21 días (&gt; 3 semanas).</summary>
    public int MiembrosSinAsistencia21Dias { get; set; }

    /// <summary>Membresías con una cuota por pagar cuya fecha límite llega en los próximos 7 días.</summary>
    public int MembresiasPorVencer7Dias { get; set; }

    /// <summary>Deportistas activos con cuotas vencidas, los mismos de la cartera en mora.</summary>
    public int DeportistasEnMora { get; set; }

    /// <summary>Pagos radicados en estado PENDIENTE de conciliación contable.</summary>
    public int PagosPendientesRevision { get; set; }

    public int TotalAlertas =>
        MiembrosSinAsistencia21Dias +
        MembresiasPorVencer7Dias +
        DeportistasEnMora +
        PagosPendientesRevision;
}

/// <summary>Detalle accionable de las 4 alertas operativas del dashboard de administración.</summary>
public class DashboardAlertsDetailDto
{
    public DateTime GeneradoEn { get; set; }
    public string? TipoFiltro { get; set; }
    public DashboardAlertsDto Resumen { get; set; } = new();
    public List<InactiveAttendanceAlertItemDto> SinAsistencia21Dias { get; set; } = [];
    public List<DueSoonAlertItemDto> CuotasPorVencer7Dias { get; set; } = [];
    public List<OverdueMemberAlertItemDto> DeportistasEnMora { get; set; } = [];
    public List<PendingPaymentAlertItemDto> PagosPendientesRevision { get; set; } = [];
}

public class InactiveAttendanceAlertItemDto
{
    public int UsuarioId { get; set; }
    public string NombreCompleto { get; set; } = string.Empty;
    public string NumeroDocumento { get; set; } = string.Empty;
    public string Modalidad { get; set; } = string.Empty;
    public string? Categoria { get; set; }
    public DateTime? UltimaAsistencia { get; set; }
    public int? DiasSinAsistir { get; set; }
}

public class DueSoonAlertItemDto
{
    public int UsuarioId { get; set; }
    public string NombreCompleto { get; set; } = string.Empty;
    public int MembresiaId { get; set; }
    public string Plan { get; set; } = string.Empty;
    public int CuotasPorPagar { get; set; }
    public decimal PorPagarCOP { get; set; }
    public DateTime FechaLimitePago { get; set; }
    public int DiasRestantes { get; set; }
}

public class OverdueMemberAlertItemDto
{
    public int UsuarioId { get; set; }
    public string NombreCompleto { get; set; } = string.Empty;
    public int CuotasVencidas { get; set; }
    public decimal DeudaAcumuladaCOP { get; set; }
    public bool AutorizadoEntrenarEnMora { get; set; }
}

public class PendingPaymentAlertItemDto
{
    public int PagoId { get; set; }
    public int UsuarioId { get; set; }
    public string NombreUsuario { get; set; } = string.Empty;
    public string TipoPago { get; set; } = string.Empty;
    public decimal MontoCOP { get; set; }
    public DateTime FechaPago { get; set; }
    public bool TieneComprobante { get; set; }
}

/// <summary>Instantánea consolidada consumida por microservicio2 (:5102) en GET /api/dashboard/metrics.</summary>
public class DashboardLiveMetricsDto
{
    public int MiembrosActivos { get; set; }
    public int MembresiasVencidas { get; set; }
    public int MembresiasPendientes { get; set; }
    public decimal IngresosTotalesAprobados { get; set; }
    public int PagosPendientesRevision { get; set; }
    public decimal MontoPendienteRevision { get; set; }
    public int PagosRechazados { get; set; }
    public int EntrenamientosProgramados { get; set; }
    public int CompetenciasActivas { get; set; }
    public decimal TasaAsistenciaPromedio { get; set; }
    public DateOnly? FechaInicioAplicada { get; set; }
    public DateOnly? FechaFinAplicada { get; set; }
    public List<IngresoMensualDto> IngresosPorMes { get; set; } = [];
}
