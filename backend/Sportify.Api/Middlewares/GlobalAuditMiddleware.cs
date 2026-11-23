using System.Security.Claims;
using Sportify.Application.DTOs.Audit;
using Sportify.Application.Interfaces;

namespace Sportify.Api.Middlewares;

/// <summary>
/// Middleware global de auditoría por rol: registra todas las operaciones de escritura (POST/PUT/PATCH/DELETE),
/// inicios de sesión y accesos de lectura sensibles (ficha médica, comprobantes, reportes y auditoría contable).
/// </summary>
public sealed class GlobalAuditMiddleware
{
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
        await _next(context);

        var method = context.Request.Method.ToUpperInvariant();
        var path = context.Request.Path.Value ?? string.Empty;

        if (!ShouldAudit(method, path))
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

            var (accion, entidad, entidadId) = ClassifyOperation(method, path);

            await auditLogService.RecordAsync(new CreateAuditLogDto
            {
                UsuarioId = userId,
                UsuarioNombre = email,
                UsuarioCorreo = email,
                Rol = role,
                Accion = accion,
                Entidad = entidad,
                EntidadId = entidadId,
                MetodoHttp = method,
                Ruta = path,
                CodigoEstado = context.Response.StatusCode,
                Detalle = $"{method} {path} ejecutado por rol {role} (HTTP {context.Response.StatusCode})",
                IpAddress = context.Connection.RemoteIpAddress?.ToString()
            });
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "No fue posible persistir la entrada automática de auditoría para {Path}", path);
        }
    }

    public static bool ShouldAudit(string method, string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase))
            return false;

        if (path.StartsWith("/api/health", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/api/microservices/status", StringComparison.OrdinalIgnoreCase) ||
            path.StartsWith("/api/audit-logs", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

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
    {
        var segments = path.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        var resource = segments.Length >= 2 ? segments[1] : "api";
        var idSegment = segments.FirstOrDefault(s => int.TryParse(s, out _));

        if (path.Contains("/auth/login", StringComparison.OrdinalIgnoreCase))
            return ("LOGIN", "Auth", idSegment);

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
}
