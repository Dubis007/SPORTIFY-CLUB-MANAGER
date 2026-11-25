using Sportify.Application.DTOs.Auth;

namespace Sportify.Application.Interfaces;

/// <summary>Interfaz del servicio de autenticación.</summary>
public interface IAuthService
{
    Task<LoginResponseDto> LoginAsync(LoginDto dto);

    /// <summary>Sesión que sigue abierta con un token nuevo, sin pasar de su tiempo máximo.</summary>
    Task<LoginResponseDto> RenewAsync(CurrentSession sesion);

    /// <summary>Sesión nueva para quien acaba de demostrar su contraseña (por ejemplo, al cambiarla).</summary>
    Task<LoginResponseDto> IssueAsync(int usuarioId);

    Task ForgotPasswordAsync(ForgotPasswordDto dto);
    Task ResetPasswordAsync(ResetPasswordDto dto);
}
