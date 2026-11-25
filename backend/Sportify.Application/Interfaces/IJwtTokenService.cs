using Sportify.Application.DTOs.Auth;
using Sportify.Domain.Entities;

namespace Sportify.Application.Interfaces;

public interface IJwtTokenService
{
    /// <summary>JWT de la sesión del usuario. Nunca vence después de <paramref name="sessionLimitUtc"/>.</summary>
    SessionToken GenerateToken(Usuario usuario, string role, DateTime sessionLimitUtc);

    /// <summary>True si la sesión se abrió con la contraseña que el usuario tiene ahora.</summary>
    bool MatchesCredential(Usuario usuario, string? credential) => false;

    bool ValidateJwtToken(string? jwtToken, out int userId, out string role)
    {
        userId = 0;
        role = string.Empty;
        return false;
    }

    string GenerateCsrfToken(int userId) => string.Empty;

    bool ValidateCsrfToken(string? csrfToken, int expectedUserId) => false;
}
