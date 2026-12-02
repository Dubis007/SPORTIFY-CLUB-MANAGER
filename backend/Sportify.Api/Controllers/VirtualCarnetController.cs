using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Sportify.Application.Interfaces;
using Sportify.Application.Security;
using Sportify.Api.Errors;

namespace Sportify.Api.Controllers;

/// <summary>
/// Controlador del Carnet Virtual para los 4 roles, gestión de fotografía y verificación pública de Código QR.
/// </summary>
[ApiController]
[Route("api/carnet")]
[Authorize]
public class VirtualCarnetController : ControllerBase
{
    private readonly IVirtualCarnetService _carnetService;

    public VirtualCarnetController(IVirtualCarnetService carnetService)
    {
        _carnetService = carnetService;
    }

    private (int UserId, string Role) GetRequesterContext()
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (!int.TryParse(userIdStr, out var userId))
            throw new UnauthorizedAccessException("Usuario no autenticado.");

        var role = User.FindFirstValue(ClaimTypes.Role)
                ?? User.FindFirstValue("role")
                ?? "MIEMBRO";

        return (userId, role);
    }

    /// <summary>Obtiene el Carnet Virtual del usuario autenticado (habilitado para ADMIN, CONTADOR, ENTRENADOR y MIEMBRO).</summary>
    [HttpGet("me")]
    public async Task<IActionResult> GetMyCarnet()
    {
        var (userId, role) = GetRequesterContext();
        var carnet = await _carnetService.GetCarnetByUserIdAsync(userId, userId, role);
        if (carnet is null) return this.NotFoundProblem("Carnet no encontrado.");
        return Ok(carnet);
    }

    /// <summary>Obtiene el Carnet Virtual de cualquier usuario por ID (Exclusivo ADMIN o el propio titular).</summary>
    [HttpGet("user/{usuarioId:int}")]
    public async Task<IActionResult> GetUserCarnet(int usuarioId)
    {
        var (requesterId, role) = GetRequesterContext();
        try
        {
            var carnet = await _carnetService.GetCarnetByUserIdAsync(usuarioId, requesterId, role);
            if (carnet is null) return this.NotFoundProblem("Carnet no encontrado.");
            return Ok(carnet);
        }
        catch (UnauthorizedAccessException ex)
        {
            return this.ForbiddenProblem(ex.Message);
        }
    }

    /// <summary>Actualiza la foto del carnet del propio usuario autenticado.</summary>
    [HttpPut("me/photo")]
    [RequestSizeLimit(FileUploadValidator.MaxRequestBodyBytes)]
    public async Task<IActionResult> UploadMyPhoto(IFormFile archivo)
    {
        var (userId, role) = GetRequesterContext();
        var updated = await _carnetService.UploadCarnetPhotoAsync(userId, archivo, userId, role);
        return Ok(updated);
    }

    /// <summary>Actualiza la foto del carnet de un usuario (Exclusivamente el propio usuario o ADMIN; nadie más).</summary>
    [HttpPut("user/{usuarioId:int}/photo")]
    [RequestSizeLimit(FileUploadValidator.MaxRequestBodyBytes)]
    public async Task<IActionResult> UploadUserPhoto(int usuarioId, IFormFile archivo)
    {
        var (requesterId, role) = GetRequesterContext();
        try
        {
            var updated = await _carnetService.UploadCarnetPhotoAsync(usuarioId, archivo, requesterId, role);
            return Ok(updated);
        }
        catch (UnauthorizedAccessException ex)
        {
            return this.ForbiddenProblem(ex.Message);
        }
    }

    /// <summary>
    /// Verificación pública sin sesión al escanear el Código QR del carnet para descuentos y beneficios comerciales.
    /// Muestra foto, nombre y estado (ACTIVO si membresía vigente o mora autorizada; INACTIVO en caso contrario).
    /// </summary>
    [HttpGet("verify/{qrToken}")]
    [AllowAnonymous]
    [EnableRateLimiting("PublicCarnetRateLimit")]
    public async Task<IActionResult> VerifyQr(string qrToken)
    {
        var verification = await _carnetService.VerifyByQrTokenAsync(qrToken);
        Response.Headers.CacheControl = "no-store";
        if (verification is null)
            return this.NotFoundProblem(
                "Este código QR no existe o se reemplazó porque cambiaron los datos del carnet. Pide ver el carnet actualizado.");

        return Ok(verification);
    }

    /// <summary>Entrega la foto asociada al token QR del carnet para su visualización al escanear el QR.</summary>
    [HttpGet("verify/{qrToken}/photo")]
    [AllowAnonymous]
    [EnableRateLimiting("PublicCarnetRateLimit")]
    public async Task<IActionResult> GetQrPhoto(string qrToken)
    {
        var photo = await _carnetService.GetPhotoByQrTokenAsync(qrToken);
        if (photo is null)
            return this.NotFoundProblem("Foto del carnet no encontrada.");

        Response.Headers.Append("Cache-Control", "no-store");
        Response.Headers["Cross-Origin-Resource-Policy"] = "cross-origin";
        return File(photo.Value.Content, photo.Value.ContentType, photo.Value.FileName);
    }
}
