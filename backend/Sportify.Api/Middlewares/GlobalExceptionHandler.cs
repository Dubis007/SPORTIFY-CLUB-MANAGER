using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sportify.Application.Exceptions;
using Sportify.Infrastructure.Persistence;
using Sportify.Api.Errors;

namespace Sportify.Api.Middlewares;

public class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger;
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (statusCode, title, detail) = exception switch
        {
            ClubSuspendedException ex => (
                StatusCodes.Status403Forbidden,
                "Servicio del club suspendido",
                ex.Message),
            ForbiddenAccessException ex => (
                StatusCodes.Status403Forbidden,
                "Acceso denegado",
                ex.Message),
            UnauthorizedAccessException ex => (
                StatusCodes.Status401Unauthorized,
                "Acceso no autorizado",
                ex.Message),
            KeyNotFoundException ex => (
                StatusCodes.Status404NotFound,
                "Recurso no encontrado",
                ex.Message),
            ArgumentException ex => (
                StatusCodes.Status400BadRequest,
                "Solicitud inválida",
                ex.Message),
            InvalidOperationException ex => (
                StatusCodes.Status400BadRequest,
                "Violación de regla de negocio",
                ex.Message),
            // Dos peticiones simultáneas guardan lo mismo: la comprobación previa no ve lo que la otra aún no confirma
            DbUpdateException ex when MySqlErrors.NumberOf(ex) == MySqlErrors.DuplicateKey => (
                StatusCodes.Status409Conflict,
                "Registro repetido",
                "Ya existe un registro con esos datos. Actualiza la página para verlo."),
            _ => (
                StatusCodes.Status500InternalServerError,
                "Error interno del servidor",
                "Ocurrio un error inesperado al procesar la solicitud. Por favor contacte al soporte si el problema persiste.")
        };

        if (statusCode == StatusCodes.Status500InternalServerError)
        {
            _logger.LogError(exception, "Ocurrio un error no controlado: {Message}", exception.Message);
        }
        else
        {
            _logger.LogWarning("Excepción controlada ({StatusCode}): {Message}", statusCode, exception.Message);
        }

        var problemDetails = ApiProblems.Create(httpContext, statusCode, detail, title);
        if (exception is ClubSuspendedException)
            problemDetails.Extensions["code"] = ClubSuspendedException.ErrorCode;

        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(problemDetails, options: (System.Text.Json.JsonSerializerOptions?)null, contentType: "application/problem+json", cancellationToken);

        return true;
    }
}
