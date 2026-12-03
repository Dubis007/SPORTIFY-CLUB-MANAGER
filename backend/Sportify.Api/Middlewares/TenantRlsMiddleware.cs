using System.Security.Claims;
using Sportify.Api.Errors;
using Sportify.Application.DTOs.Auth;
using Sportify.Application.Exceptions;
using Sportify.Application.Interfaces;

namespace Sportify.Api.Middlewares;

/// <summary>
/// Middleware que inicializa el aislamiento multi-club (<c>ClubId</c>) y por modalidad/sede opcional (<c>TenantId</c>),
/// aplicando además el bloqueo inmediato en cascada cuando el club o la cuenta han sido suspendidos.
/// </summary>
public sealed class TenantRlsMiddleware
{
    public const string SupportClubHeader = "X-Sportify-Club-Id";

    private readonly RequestDelegate _next;

    public TenantRlsMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(
        HttpContext context,
        ITenantRlsContext rlsContext,
        IClubAccessEvaluator? accessEvaluator = null)
    {
        int? tenantId = null;

        if (context.Request.Headers.TryGetValue("X-Tenant-Id", out var tenantHeader) &&
            int.TryParse(tenantHeader.FirstOrDefault(), out var parsedHeaderTenant) &&
            parsedHeaderTenant > 0)
        {
            tenantId = parsedHeaderTenant;
        }
        else if (int.TryParse(context.User.FindFirst("tenant_id")?.Value ?? context.User.FindFirst("sede_id")?.Value, out var parsedClaimTenant) &&
                 parsedClaimTenant > 0)
        {
            tenantId = parsedClaimTenant;
        }

        var userIdStr = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                     ?? context.User.FindFirst("sub")?.Value;
        int? userId = int.TryParse(userIdStr, out var parsedUserId) ? parsedUserId : null;
        var role = context.User.FindFirst(ClaimTypes.Role)?.Value
                ?? context.User.FindFirst("role")?.Value;

        int? tokenClubId = int.TryParse(context.User.FindFirst(SessionClaims.ClubId)?.Value, out var parsedClubId) && parsedClubId > 0
            ? parsedClubId
            : null;

        var isAuthenticated = context.User.Identity?.IsAuthenticated == true && userId.HasValue;

        if (isAuthenticated)
        {
            var isSuperAdmin = string.Equals(role, "SUPERADMIN", StringComparison.OrdinalIgnoreCase);

            if (accessEvaluator is not null)
            {
                var decision = await accessEvaluator.EvaluateAsync(
                    userId!.Value,
                    tokenClubId,
                    role,
                    context.RequestAborted);

                if (decision.Status == ClubAccessStatus.AccountDisabled)
                {
                    if (decision.ClubId.HasValue)
                        context.Items[GlobalAuditMiddleware.ClubIdItemKey] = decision.ClubId.Value;

                    var problem = ApiProblems.Create(
                        context,
                        StatusCodes.Status401Unauthorized,
                        decision.Message ?? "La cuenta se encuentra desactivada.");
                    context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    await context.Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json");
                    return;
                }

                if (decision.Status == ClubAccessStatus.ClubSuspended)
                {
                    if (decision.ClubId.HasValue)
                        context.Items[GlobalAuditMiddleware.ClubIdItemKey] = decision.ClubId.Value;

                    var problem = ApiProblems.Create(
                        context,
                        StatusCodes.Status403Forbidden,
                        decision.Message ?? "El servicio del club se encuentra suspendido temporalmente.",
                        "Servicio del club suspendido");
                    problem.Extensions["code"] = ClubSuspendedException.ErrorCode;

                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    await context.Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json");
                    return;
                }

                tokenClubId = decision.ClubId ?? tokenClubId;
            }

            int? effectiveClubId = tokenClubId;
            if (isSuperAdmin)
            {
                effectiveClubId = null;
                if (context.Request.Headers.TryGetValue(SupportClubHeader, out var supportHeader) &&
                    int.TryParse(supportHeader.FirstOrDefault(), out var supportClubId) &&
                    supportClubId > 0)
                {
                    effectiveClubId = supportClubId;
                }
                else if (RequiresClubScopeForSuperAdmin(context.Request.Path.Value))
                {
                    var problem = ApiProblems.Create(
                        context,
                        StatusCodes.Status400BadRequest,
                        "Selecciona primero un club desde la consola SuperAdmin para operar en Modo Soporte.");
                    context.Response.StatusCode = StatusCodes.Status400BadRequest;
                    await context.Response.WriteAsJsonAsync(problem, options: null, contentType: "application/problem+json");
                    return;
                }
            }

            if (effectiveClubId.HasValue)
                context.Items[GlobalAuditMiddleware.ClubIdItemKey] = effectiveClubId.Value;

            rlsContext.EnableRls(tenantId, userId, role, clubId: effectiveClubId);
        }
        else if (tenantId.HasValue)
        {
            rlsContext.EnableRls(tenantId, userId, role, clubId: null);
        }

        try
        {
            await _next(context);
        }
        finally
        {
            rlsContext.DisableRls();
        }
    }

    private static bool RequiresClubScopeForSuperAdmin(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
            return false;

        string[] globalPrefixes =
        [
            "/api/superadmin",
            "/api/auth",
            "/api/profile",
            "/api/audit-logs",
            "/api/health",
            "/api/microservices",
            "/api/carnet/verify",
            "/api/users/catalogs"
        ];

        return !globalPrefixes.Any(prefix => path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }
}
