namespace Sportify.Application.DTOs.Auth;

/// <summary>Claims propios de la sesión dentro del JWT.</summary>
public static class SessionClaims
{
    /// <summary>Momento (Unix) hasta el que se puede renovar la sesión.</summary>
    public const string Limit = "session_limit";

    /// <summary>Huella de la contraseña con la que se abrió la sesión.</summary>
    public const string Credential = "cred";

    /// <summary>Identificador del club aislado al que pertenece el usuario autenticado.</summary>
    public const string ClubId = "club_id";

    /// <summary>Nombre visible del club al que pertenece el usuario autenticado.</summary>
    public const string ClubName = "club_nombre";
}

/// <summary>JWT recién firmado y el momento en que vence.</summary>
public sealed record SessionToken(string Token, DateTime ExpiraUtc);

/// <summary>Sesión que trae el JWT de la petición.</summary>
public sealed record CurrentSession(int UsuarioId, DateTime? LimiteUtc, string? Credencial);
