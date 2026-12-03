namespace Sportify.Application.DTOs.Carnet;

/// <summary>DTO del Carnet Virtual habilitado para los 4 roles (ADMIN, CONTADOR, ENTRENADOR, MIEMBRO).</summary>
public class VirtualCarnetDto
{
    public int UsuarioId { get; set; }
    public int? ClubId { get; set; }
    public string? ClubNombre { get; set; }
    public string NombreCompleto { get; set; } = string.Empty;
    public string Rol { get; set; } = string.Empty;
    public string Modalidad { get; set; } = "ESCUELA";
    public string? Categoria { get; set; }
    public string EstadoCarnet { get; set; } = "ACTIVO"; // ACTIVO | INACTIVO | CLUB_SUSPENDIDO
    public string MotivoEstado { get; set; } = string.Empty;
    public bool ClubSuspendido { get; set; }
    public bool AutorizadoEntrenarEnMora { get; set; }
    public bool TieneFoto { get; set; }
    public string? FotoUrl { get; set; }
    public string QrToken { get; set; } = string.Empty;
    public string QrVerificationPath { get; set; } = string.Empty;
    public DateTime EmitidoEnColombia { get; set; }
}

/// <summary>DTO público mínimo al escanear el código QR (sin exponer correo, documento ni datos médicos).</summary>
public class PublicCarnetVerificationDto
{
    public string? ClubNombre { get; set; }
    public string NombreCompleto { get; set; } = string.Empty;
    public string Rol { get; set; } = string.Empty;
    public string Modalidad { get; set; } = "ESCUELA";
    public string? Categoria { get; set; }
    public string EstadoCarnet { get; set; } = "INACTIVO"; // ACTIVO | INACTIVO | CLUB_SUSPENDIDO
    public string MotivoEstado { get; set; } = string.Empty;
    public bool ClubSuspendido { get; set; }
    public bool AptoBeneficiosComerciales { get; set; }
    public bool TieneFoto { get; set; }
    public string? FotoUrl { get; set; }
    public DateTime VerificadoEnColombia { get; set; }
}
