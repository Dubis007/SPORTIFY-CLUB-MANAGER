using System.Security.Claims;
using Sportify.Application.DTOs.Auth;

namespace Sportify.Api.Extensions;

/// <summary>Lee la sesión del JWT y entrega los tokens de una sesión nueva.</summary>
public static class SessionHttpExtensions
{
    public static CurrentSession ReadSession(this ClaimsPrincipal user)
    {
        var userId = user.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? user.FindFirst("sub")?.Value;
        var limit = user.FindFirst(SessionClaims.Limit)?.Value;

        return new CurrentSession(
            int.TryParse(userId, out var id) ? id : 0,
            long.TryParse(limit, out var unix) ? DateTimeOffset.FromUnixTimeSeconds(unix).UtcDateTime : null,
            user.FindFirst(SessionClaims.Credential)?.Value);
    }

    /// <summary>Token anti-CSRF en el encabezado y en la cookie, que vence junto con la sesión.</summary>
    public static void AppendSessionTokens(this HttpResponse response, LoginResponseDto session)
    {
        response.Headers.CacheControl = "no-store";
        if (string.IsNullOrWhiteSpace(session.CsrfToken))
            return;

        response.Headers["X-CSRF-TOKEN"] = session.CsrfToken;
        response.Cookies.Append("XSRF-TOKEN", session.CsrfToken, new CookieOptions
        {
            HttpOnly = false,
            SameSite = SameSiteMode.Strict,
            Secure = response.HttpContext.Request.IsHttps,
            Expires = session.TokenExpira
        });
    }
}
