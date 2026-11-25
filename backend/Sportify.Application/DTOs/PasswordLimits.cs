namespace Sportify.Application.DTOs;

/// <summary>Largo de una contraseña nueva. El inicio de sesión exige el mismo mínimo: una más corta dejaba la cuenta sin acceso.</summary>
public static class PasswordLimits
{
    public const int Min = 8;

    /// <summary>BCrypt solo usa los primeros 72 bytes: lo que sobra no protegería nada.</summary>
    public const int Max = 72;

    public const string Message = "La contraseña debe tener entre 8 y 72 caracteres";
}
