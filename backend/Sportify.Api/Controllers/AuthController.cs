using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Sportify.Api.Middlewares;
using Sportify.Application.DTOs.Auth;
using Sportify.Application.Interfaces;

namespace Sportify.Api.Controllers;

[ApiController]
[Route("api/auth")]
[EnableRateLimiting("AuthRateLimit")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly IJwtTokenService _jwtTokenService;

    public AuthController(IAuthService authService, IJwtTokenService jwtTokenService)
    {
        _authService = authService;
        _jwtTokenService = jwtTokenService;
    }

    /// <summary>Inicia sesion y retorna un token JWT junto con su token anti-CSRF.</summary>
    [HttpPost("login")]
    [ProducesResponseType(typeof(LoginResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login([FromBody] LoginDto dto)
    {
        // La petición de login llega sin token: la bitácora toma de aquí el correo intentado y, si entra, quién es
        var httpContext = HttpContext;
        if (httpContext is not null)
            httpContext.Items[GlobalAuditMiddleware.LoginEmailItemKey] = dto.Correo;

        var response = await _authService.LoginAsync(dto);

        if (httpContext is not null)
        {
            httpContext.Items[GlobalAuditMiddleware.LoginUserIdItemKey] = response.Usuario.Id;
            httpContext.Items[GlobalAuditMiddleware.LoginRoleItemKey] = response.Usuario.Rol;
        }

        if (!string.IsNullOrWhiteSpace(response.CsrfToken) && Response != null)
        {
            Response.Headers["X-CSRF-TOKEN"] = response.CsrfToken;
            Response.Cookies.Append("XSRF-TOKEN", response.CsrfToken, new CookieOptions
            {
                HttpOnly = false,
                SameSite = SameSiteMode.Strict,
                Secure = Request?.IsHttps ?? false,
                Expires = response.TokenExpira
            });
        }

        return Ok(response);
    }

    /// <summary>Entrega un token anti-CSRF nuevo a quien tiene la sesión abierta.</summary>
    [HttpGet("csrf-token")]
    [Authorize]
    [EnableRateLimiting("SessionRateLimit")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult GetCsrfToken()
    {
        var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        if (!int.TryParse(userIdClaim, out var userId))
            return Unauthorized();

        var csrfToken = _jwtTokenService.GenerateCsrfToken(userId);
        Response.Headers["X-CSRF-TOKEN"] = csrfToken;
        Response.Headers.CacheControl = "no-store";
        return Ok(new { csrfToken });
    }

    /// <summary>Solicita recuperacion de contrasena (envia PIN por email con vigencia de 15 minutos).</summary>
    [HttpPost("forgot-password")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordDto dto)
    {
        await _authService.ForgotPasswordAsync(dto);
        return Ok(new { message = "Si el correo existe, recibiras un PIN de recuperacion." });
    }

    /// <summary>Resetea la contrasena usando el PIN recibido.</summary>
    [HttpPost("reset-password")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordDto dto)
    {
        await _authService.ResetPasswordAsync(dto);
        return Ok(new { message = "Contrasena actualizada exitosamente." });
    }
}
