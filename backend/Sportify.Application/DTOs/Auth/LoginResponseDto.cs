namespace Sportify.Application.DTOs.Auth;

/// <summary>DTO de respuesta tras un inicio de sesión exitoso.</summary>
public class LoginResponseDto
{
    /// <summary>JWT generado para la sesión.</summary>
    public string Token { get; set; } = string.Empty;

    /// <summary>Token anti-CSRF firmado criptográficamente para proteger mutaciones de estado.</summary>
    public string CsrfToken { get; set; } = string.Empty;

    /// <summary>Fecha y hora de expiración del token.</summary>
    public DateTime TokenExpira { get; set; }

    /// <summary>Información básica del usuario autenticado.</summary>
    public UsuarioInfoDto Usuario { get; set; } = new();
}

/// <summary>Datos básicos del usuario incluidos en la respuesta de login.</summary>
public class UsuarioInfoDto
{
    public int Id { get; set; }
    public int? ClubId { get; set; }
    public string? ClubNombre { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Apellido { get; set; } = string.Empty;
    public string Correo { get; set; } = string.Empty;
    public string Rol { get; set; } = string.Empty;
    public string TipoDocumento { get; set; } = "CC";
    public string NumeroDocumento { get; set; } = string.Empty;
    public bool RequiereActualizarDocumento { get; set; }
    public string Modalidad { get; set; } = "ESCUELA";
    public string? Categoria { get; set; }
    public string PreferenciaTema { get; set; } = "system"; // light | dark | system
}
