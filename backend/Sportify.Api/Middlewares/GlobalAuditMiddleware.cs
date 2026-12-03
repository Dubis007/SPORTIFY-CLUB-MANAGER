using System.Security.Claims;
using Sportify.Application.DTOs.Audit;
using Sportify.Application.Interfaces;

namespace Sportify.Api.Middlewares;

/// <summary>
/// Middleware global de auditoría por rol: registra todas las operaciones de escritura (POST/PUT/PATCH/DELETE),
/// inicios de sesión (exitosos y fallidos), accesos de lectura sensibles (ficha médica, comprobantes, reportes y
/// auditoría contable) y cualquier petición rechazada por falta de sesión o de permisos (401/403).
/// Se registra por fuera del manejador de excepciones y de la autorización (ver Program.cs), así que guarda el
/// código de estado que realmente recibió el cliente, también cuando lo corta un [Authorize] o una excepción.
/// </summary>
public sealed class GlobalAuditMiddleware
{
    /// <summary>Correo con el que se intentó iniciar sesión. Lo deja AuthController antes de validar las credenciales.</summary>
    public const string LoginEmailItemKey = "Audit:LoginEmail";

    /// <summary>Id del usuario que acaba de iniciar sesión (la petición de login llega sin token).</summary>
    public const string LoginUserIdItemKey = "Audit:LoginUserId";

    /// <summary>Rol del usuario que acaba de iniciar sesión.</summary>
    public const string LoginRoleItemKey = "Audit:LoginRole";

    /// <summary>Identificador del club al que pertenece la operación auditada (del token, login o modo soporte).</summary>
    public const string ClubIdItemKey = "Audit:ClubId";

    /// <summary>Acción que la ruta sola no dice, como si un cambio de estado activó o desactivó la cuenta.</summary>
    public const string ActionItemKey = "Audit:Action";

    /// <summary>Detalle personalizado de auditoría (por ejemplo, cuántos deportistas se trasladaron al desactivar una sede).</summary>
    public const string DetailItemKey = "Audit:Detail";

    // Largos de las columnas de AuditLogs: un valor más largo haría fallar el INSERT y se perdería el registro
    private const int MaxUserLength = 200;
    private const int MaxPathLength = 300;
    private const int MaxDetailLength = 1000;

    private static readonly string[] SensitiveReadPrefixes =
    [
        "/api/medical-records",
        "/api/receipts",
        "/api/reports",
        "/api/attendance-billing"
    ];

    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalAuditMiddleware> _logger;

    public GlobalAuditMiddleware(RequestDelegate next, ILogger<GlobalAuditMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, IAuditLogService auditLogService)
    {
        var unhandledException = false;
        try
        {
            await _next(context);
        }
        catch
        {
            unhandledException = true;
            throw;
        }
        finally
        {
            await RecordAsync(context, auditLogService, unhandledException);
        }
    }

    private async Task RecordAsync(HttpContext context, IAuditLogService auditLogService, bool unhandledException)
    {
        var method = context.Request.Method.ToUpperInvariant();
        var path = context.Request.Path.Value ?? string.Empty;
        var statusCode = unhandledException ? StatusCodes.Status500InternalServerError : context.Response.StatusCode;

        if (!ShouldAudit(method, path, statusCode))
            return;

        try
        {
            var userIdStr = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                         ?? context.User.FindFirst("sub")?.Value;
            int? userId = int.TryParse(userIdStr, out var parsedId) ? parsedId : null;

            var email = context.User.FindFirst(ClaimTypes.Email)?.Value
                     ?? context.User.FindFirst("email")?.Value
                     ?? string.Empty;

            var role = context.User.FindFirst(ClaimTypes.Role)?.Value
                    ?? context.User.FindFirst("role")?.Value
                    ?? "ANONIMO";

            // El inicio de sesión llega sin token: la identidad la deja AuthController en HttpContext.Items
            if (userId is null && context.Items.TryGetValue(LoginUserIdItemKey, out var loginUserId) && loginUserId is int loginId)
                userId = loginId;
            if (string.IsNullOrEmpty(email) && context.Items.TryGetValue(LoginEmailItemKey, out var loginEmail) && loginEmail is string attemptedEmail)
                email = attemptedEmail.Trim();
            if (role == "ANONIMO" && context.Items.TryGetValue(LoginRoleItemKey, out var loginRole) && loginRole is string loginRoleName && !string.IsNullOrWhiteSpace(loginRoleName))
                role = loginRoleName;

            email = Truncate(email, MaxUserLength);
            var (accion, entidad, entidadId) = ClassifyOperation(method, path, statusCode);
            if (context.Items.TryGetValue(ActionItemKey, out var explicitAction) && explicitAction is string actionName)
                accion = actionName;

            var detalle = context.Items.TryGetValue(DetailItemKey, out var explicitDetail)
                          && explicitDetail is string customDetail
                          && !string.IsNullOrWhiteSpace(customDetail)
                ? customDetail
                : $"{method} {path} ejecutado por rol {role} (HTTP {statusCode})";

            int? clubId = null;
            if (context.Items.TryGetValue(ClubIdItemKey, out var itemClubObj) && itemClubObj is int itemClubId && itemClubId > 0)
                clubId = itemClubId;
            else if (int.TryParse(context.User.FindFirst("club_id")?.Value, out var claimClubId) && claimClubId > 0)
                clubId = claimClubId;

            await auditLogService.RecordAsync(new CreateAuditLogDto
            {
                ClubId = clubId,
                UsuarioId = userId,
                UsuarioNombre = email,
                UsuarioCorreo = email,
                Rol = role,
                Accion = accion,
                Entidad = entidad,
                EntidadId = entidadId,
                MetodoHttp = method,
                Ruta = Truncate(path, MaxPathLength),
                CodigoEstado = statusCode,
                Detalle = Truncate(detalle, MaxDetailLength),
                IpAddress = context.Connection.RemoteIpAddress?.ToString()
            });
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "No fue posible persistir la entrada automática de auditoría para {Path}", path);
        }
    }

    public static bool ShouldAudit(string method, string path) => ShouldAudit(method, path, StatusCodes.Status200OK);

    public static bool ShouldAudit(string method, string path, int statusCode)
    {
        if (string.IsNullOrWhiteSpace(path) || !path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
            return false;

        if (path.StartsWith("/api/health", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/api/microservices/status", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        // Un intento rechazado por falta de sesión o de permisos siempre se registra, sea cual sea el método o la ruta
        if (statusCode is StatusCodes.Status401Unauthorized or StatusCodes.Status403Forbidden)
            return true;

        if (path.StartsWith("/api/audit-logs", StringComparison.OrdinalIgnoreCase))
            return false;

        if (method is "POST" or "PUT" or "PATCH" or "DELETE")
            return true;

        if (method == "GET")
        {
            return SensitiveReadPrefixes.Any(prefix =>
                path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
        }

        return false;
    }

    public static (string Accion, string Entidad, string? EntidadId) ClassifyOperation(string method, string path)
        => ClassifyOperation(method, path, StatusCodes.Status200OK);

    public static (string Accion, string Entidad, string? EntidadId) ClassifyOperation(string method, string path, int statusCode)
    {
        var segments = path.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        var resource = segments.Length >= 2 ? segments[1] : "api";
        var idSegment = segments.FirstOrDefault(s => int.TryParse(s, out _));

        if (path.Contains("/auth/login", StringComparison.OrdinalIgnoreCase))
            return (statusCode is >= 200 and < 300 ? "LOGIN" : "LOGIN_FAILED", "Auth", idSegment);

        if (statusCode is StatusCodes.Status401Unauthorized or StatusCodes.Status403Forbidden)
            return ("ACCESS_DENIED", resource, idSegment);

        if (path.Contains("/auth/renew", StringComparison.OrdinalIgnoreCase))
            return ("SESSION_RENEWED", "Auth", idSegment);

        if (path.Contains("/promote", StringComparison.OrdinalIgnoreCase))
            return ("PROMOTE", "Usuario", idSegment);

        if (path.Contains("/approve", StringComparison.OrdinalIgnoreCase))
            return ("APPROVE", "Pago", idSegment);

        if (path.Contains("/reject", StringComparison.OrdinalIgnoreCase))
            return ("REJECT", "Pago", idSegment);

        var accion = method switch
        {
            "GET" => "SENSITIVE_READ",
            "POST" => "CREATE",
            "PUT" or "PATCH" => "UPDATE",
            "DELETE" => "DELETE",
            _ => "ACTION"
        };

        return (accion, resource, idSegment);
    }

    private static string Truncate(string value, int maxLength) =>
        value.Length <= maxLength ? value : value[..maxLength];
}
