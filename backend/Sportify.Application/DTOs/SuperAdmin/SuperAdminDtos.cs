using System.ComponentModel.DataAnnotations;
using Sportify.Application.DTOs.Audit;
using Sportify.Application.DTOs.Locations;
using Sportify.Application.DTOs.MembershipPlans;
using Sportify.Domain.Entities;

namespace Sportify.Application.DTOs.SuperAdmin;

public class SuperAdminPlatformOverviewDto
{
    public int TotalClubes { get; set; }
    public int ClubesActivos { get; set; }
    public int ClubesPorVencer { get; set; }
    public int ClubesEnGracia { get; set; }
    public int ClubesSuspendidos { get; set; }
    public int TotalUsuariosPlataforma { get; set; }
    public int TotalDeportistasPlataforma { get; set; }
    public decimal RecaudoLicenciasMesActualCOP { get; set; }
    public decimal RecaudoLicenciasHistoricoCOP { get; set; }
    public DateTime GeneradoEnColombia { get; set; }
    public IReadOnlyList<ClubLicenseSummaryDto> Clubes { get; set; } = [];
}

public class ClubLicenseSummaryDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Codigo { get; set; } = string.Empty;
    public string? Nit { get; set; }
    public string? CorreoContacto { get; set; }
    public string? TelefonoContacto { get; set; }
    public string Ciudad { get; set; } = string.Empty;

    public string PlanLicencia { get; set; } = Club.PlanMensual;
    public decimal ValorLicenciaCOP { get; set; }
    public string EstadoLicencia { get; set; } = Club.EstadoActivo;
    public string EstadoComercial { get; set; } = Club.EstadoActivo;
    public bool Activo { get; set; }
    public bool EstaOperativo { get; set; }
    public DateTime FechaInicioLicencia { get; set; }
    public DateTime FechaVencimientoLicencia { get; set; }
    public int DiasGracia { get; set; }
    public string? MotivoSuspension { get; set; }
    public DateTime CreadoEn { get; set; }

    public int AdminsActivos { get; set; }
    public int TotalUsuarios { get; set; }
    public int DeportistasActivos { get; set; }
    public int SedesCount { get; set; }
    public decimal IngresosDeportivosAprobadosCOP { get; set; }
    public decimal TotalPagadoLicenciasCOP { get; set; }
    public IReadOnlyList<ClubAdminAccountDto> Admins { get; set; } = [];
}

public class ClubAdminAccountDto
{
    public int Id { get; set; }
    public int ClubId { get; set; }
    public string NombreCompleto { get; set; } = string.Empty;
    public string Correo { get; set; } = string.Empty;
    public bool Activo { get; set; }
    public DateTime CreadoEn { get; set; }
}

public class CreateClubDto
{
    [Required(ErrorMessage = "El nombre del club es obligatorio.")]
    [MaxLength(150)]
    public string Nombre { get; set; } = string.Empty;

    [MaxLength(80)]
    public string? Codigo { get; set; }

    [MaxLength(50)]
    public string? Nit { get; set; }

    [MaxLength(256)]
    public string? CorreoContacto { get; set; }

    [MaxLength(50)]
    public string? TelefonoContacto { get; set; }

    [MaxLength(100)]
    public string Ciudad { get; set; } = "Bogotá";

    public string PlanLicencia { get; set; } = Club.PlanMensual;
    public decimal ValorLicenciaCOP { get; set; } = 180_000m;
    public DateTime? FechaVencimientoLicencia { get; set; }
    public int DiasGracia { get; set; } = 5;

    // Administrador inicial asignado al club
    [Required(ErrorMessage = "El nombre del administrador del club es obligatorio.")]
    [MaxLength(100)]
    public string AdminNombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "El apellido del administrador del club es obligatorio.")]
    [MaxLength(100)]
    public string AdminApellido { get; set; } = string.Empty;

    [Required(ErrorMessage = "El correo del administrador del club es obligatorio.")]
    [EmailAddress(ErrorMessage = "El correo del administrador no es válido.")]
    [MaxLength(256)]
    public string AdminCorreo { get; set; } = string.Empty;

    [Required(ErrorMessage = "La contraseña inicial del administrador es obligatoria.")]
    [MinLength(8, ErrorMessage = "La contraseña inicial debe tener al menos 8 caracteres.")]
    public string AdminContrasena { get; set; } = string.Empty;

    public string? AdminTipoDocumento { get; set; } = "CC";
    public string? AdminNumeroDocumento { get; set; }

    public decimal PlanEscuelaPrecioCOP { get; set; } = 60_000m;
    public decimal PlanClubPrecioCOP { get; set; } = 120_000m;
}

public class UpdateClubLicenseDto
{
    [Required(ErrorMessage = "El nombre del club es obligatorio.")]
    [MaxLength(150)]
    public string Nombre { get; set; } = string.Empty;

    [MaxLength(50)]
    public string? Nit { get; set; }

    [MaxLength(256)]
    public string? CorreoContacto { get; set; }

    [MaxLength(50)]
    public string? TelefonoContacto { get; set; }

    [Required(ErrorMessage = "La ciudad es obligatoria.")]
    [MaxLength(100)]
    public string Ciudad { get; set; } = "Bogotá";

    public string PlanLicencia { get; set; } = Club.PlanMensual;
    public decimal ValorLicenciaCOP { get; set; }
    public DateTime FechaVencimientoLicencia { get; set; }
    public int DiasGracia { get; set; } = 5;
}

public class SetClubCascadeStatusDto
{
    public bool Activo { get; set; }
    public string? EstadoLicencia { get; set; }
    [MaxLength(500)]
    public string? Motivo { get; set; }
}

public class ClubCascadeStatusResultDto
{
    public int ClubId { get; set; }
    public string ClubNombre { get; set; } = string.Empty;
    public bool Activo { get; set; }
    public string EstadoLicencia { get; set; } = string.Empty;
    public string? MotivoSuspension { get; set; }
    public int UsuariosAfectadosEnCascada { get; set; }
    public int AdminsEnClub { get; set; }
    public string Mensaje { get; set; } = string.Empty;
}

public class CreateClubAdminDto
{
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [MaxLength(100)]
    public string Nombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "El apellido es obligatorio.")]
    [MaxLength(100)]
    public string Apellido { get; set; } = string.Empty;

    [Required(ErrorMessage = "El correo es obligatorio.")]
    [EmailAddress(ErrorMessage = "El correo no es válido.")]
    [MaxLength(256)]
    public string Correo { get; set; } = string.Empty;

    [Required(ErrorMessage = "La contraseña inicial es obligatoria.")]
    [MinLength(8, ErrorMessage = "La contraseña debe tener al menos 8 caracteres.")]
    public string Contrasena { get; set; } = string.Empty;

    public string? TipoDocumento { get; set; } = "CC";
    public string? NumeroDocumento { get; set; }
}

public class SetClubAdminStatusDto
{
    public bool Activo { get; set; }
    public bool SuspenderTodoElClubEnCascada { get; set; }
    [MaxLength(500)]
    public string? Motivo { get; set; }
}

public class ResetClubAdminPasswordDto
{
    [Required(ErrorMessage = "La nueva contraseña es obligatoria.")]
    [MinLength(8, ErrorMessage = "La nueva contraseña debe tener al menos 8 caracteres.")]
    public string NuevaContrasena { get; set; } = string.Empty;
}

public class LicensePaymentDto
{
    public int Id { get; set; }
    public int ClubId { get; set; }
    public string ClubNombre { get; set; } = string.Empty;
    public decimal MontoCOP { get; set; }
    public string PlanLicencia { get; set; } = string.Empty;
    public string PeriodoCubierto { get; set; } = string.Empty;
    public string MetodoPago { get; set; } = string.Empty;
    public string? Referencia { get; set; }
    public DateTime FechaPago { get; set; }
    public DateTime? FechaVencimientoAnterior { get; set; }
    public DateTime NuevaFechaVencimiento { get; set; }
    public string? Observaciones { get; set; }
    public int? RegistradoPorId { get; set; }
    public string RegistradoPorNombre { get; set; } = string.Empty;
}

public class RegisterLicensePaymentDto
{
    [Range(1000, 500_000_000, ErrorMessage = "El monto del pago de licencia debe ser de al menos $1.000 COP.")]
    public decimal MontoCOP { get; set; }

    public string PlanLicencia { get; set; } = Club.PlanMensual;

    [Required(ErrorMessage = "Indica el periodo cubierto por este pago de licencia.")]
    [MaxLength(100)]
    public string PeriodoCubierto { get; set; } = string.Empty;

    [MaxLength(50)]
    public string MetodoPago { get; set; } = "TRANSFERENCIA";

    [MaxLength(120)]
    public string? Referencia { get; set; }

    public DateTime? NuevaFechaVencimiento { get; set; }
    public bool ReactivarClubAutomaticamente { get; set; } = true;

    [MaxLength(500)]
    public string? Observaciones { get; set; }
}

public class ClubDetailedInspectionDto
{
    public ClubLicenseSummaryDto Club { get; set; } = new();
    public IReadOnlyList<LocationDto> Sedes { get; set; } = [];
    public IReadOnlyList<MembershipPlanDto> PlanesMembresia { get; set; } = [];
    public int MembresiasActivas { get; set; }
    public int MembresiasPendientes { get; set; }
    public int MembresiasSuspendidas { get; set; }
    public int PagosPendientesRevision { get; set; }
    public int EntrenamientosActivos { get; set; }
    public int CompetenciasActivas { get; set; }
    public IReadOnlyList<LicensePaymentDto> HistorialPagosLicencia { get; set; } = [];
    public IReadOnlyList<AuditLogDto> BitacoraReciente { get; set; } = [];
}
