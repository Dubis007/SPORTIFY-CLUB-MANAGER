using Microsoft.AspNetCore.Mvc;

namespace Sportify.Api.Errors;

/// <summary>
/// Todas las respuestas de error de la API tienen la misma forma: ProblemDetails (RFC 9457) con
/// <c>status</c>, un <c>title</c> en español según el código, el motivo en <c>detail</c> y la ruta en <c>instance</c>.
/// La usan los controladores, el filtro XSS, el middleware CSRF y <see cref="Middlewares.GlobalExceptionHandler"/>.
/// </summary>
public static class ApiProblems
{
    public const string SessionWithoutUser = "La sesión no identifica al usuario. Inicia sesión de nuevo.";
    public const string AccessDenied = "No tienes permiso para consultar estos datos.";

    public static string TitleFor(int statusCode) => statusCode switch
    {
        StatusCodes.Status400BadRequest => "Solicitud inválida",
        StatusCodes.Status401Unauthorized => "Acceso no autorizado",
        StatusCodes.Status403Forbidden => "Acceso denegado",
        StatusCodes.Status404NotFound => "Recurso no encontrado",
        StatusCodes.Status409Conflict => "Registro repetido",
        StatusCodes.Status429TooManyRequests => "Demasiadas solicitudes",
        _ => "Error interno del servidor"
    };

    public static ProblemDetails Create(HttpContext? httpContext, int statusCode, string detail, string? title = null) => new()
    {
        Status = statusCode,
        Title = title ?? TitleFor(statusCode),
        Detail = detail,
        Instance = httpContext?.Request.Path.Value
    };

    public static BadRequestObjectResult BadRequestProblem(this ControllerBase controller, string detail) =>
        new(Create(controller.HttpContext, StatusCodes.Status400BadRequest, detail));

    public static UnauthorizedObjectResult UnauthorizedProblem(this ControllerBase controller, string detail = SessionWithoutUser) =>
        new(Create(controller.HttpContext, StatusCodes.Status401Unauthorized, detail));

    public static ObjectResult ForbiddenProblem(this ControllerBase controller, string detail = AccessDenied) =>
        new(Create(controller.HttpContext, StatusCodes.Status403Forbidden, detail)) { StatusCode = StatusCodes.Status403Forbidden };

    public static NotFoundObjectResult NotFoundProblem(this ControllerBase controller, string detail) =>
        new(Create(controller.HttpContext, StatusCodes.Status404NotFound, detail));
}
