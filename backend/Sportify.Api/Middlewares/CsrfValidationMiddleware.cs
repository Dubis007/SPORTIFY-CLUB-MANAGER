using System.Security.Claims;
using Sportify.Application.Interfaces;
using Sportify.Api.Errors;

namespace Sportify.Api.Middlewares;

/// <summary>
/// Exige el encabezado X-CSRF-TOKEN en toda petición con sesión que no sea de lectura. El token va firmado y solo le sirve
/// al usuario al que se le entregó. Antes se revisaba únicamente si el cliente lo enviaba: bastaba con omitirlo.
/// </summary>
public sealed class CsrfValidationMiddleware
{
    /// <summary>Con este código el cliente distingue el rechazo de uno por permisos: pide un token nuevo y repite.</summary>
    public const string InvalidTokenCode = "CSRF_TOKEN_INVALID";

    // No usan la sesión, aunque el navegador envíe una que tenía guardada
    private static readonly HashSet<string> SessionlessPaths = new(StringComparer.OrdinalIgnoreCase)
    {
        "/api/auth/login",
        "/api/auth/forgot-password",
        "/api/auth/reset-password"
    };

    private readonly RequestDelegate _next;

    public CsrfValidationMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, IJwtTokenService jwtTokenService)
    {
        if (RequiresToken(context) && !HasValidToken(context, jwtTokenService))
        {
            var problem = ApiProblems.Create(
                context,
                StatusCodes.Status403Forbidden,
                "La petición no trae un token de seguridad válido para esta sesión. Intenta de nuevo.");
            // El frontend reconoce este código para pedir un token nuevo y repetir la petición una sola vez
            problem.Extensions["code"] = InvalidTokenCode;
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(problem, options: (System.Text.Json.JsonSerializerOptions?)null, contentType: "application/problem+json");
            return;
        }

        await _next(context);
    }

    // Sin sesión no hay nada que proteger: [Authorize] ya respondió 401 donde hace falta
    private static bool RequiresToken(HttpContext context) =>
        context.User.Identity?.IsAuthenticated == true
        && !IsReadOnly(context.Request.Method)
        && !SessionlessPaths.Contains((context.Request.Path.Value ?? string.Empty).TrimEnd('/'));

    private static bool IsReadOnly(string method) =>
        HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method) || HttpMethods.IsTrace(method);

    private static bool HasValidToken(HttpContext context, IJwtTokenService jwtTokenService)
    {
        var token = context.Request.Headers["X-CSRF-TOKEN"].FirstOrDefault()
                 ?? context.Request.Headers["X-XSRF-TOKEN"].FirstOrDefault();
        var userIdClaim = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                       ?? context.User.FindFirst("sub")?.Value;

        return int.TryParse(userIdClaim, out var userId) && jwtTokenService.ValidateCsrfToken(token, userId);
    }
}
