using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Sportify.Api.Extensions;
using Sportify.Application.Interfaces;
using Sportify.Api.Errors;

namespace Sportify.Api.Controllers;

public record UpdateBirthDateRequest(DateTime? FechaNacimiento);
public record UpdateThemePreferenceRequest(string PreferenciaTema);
public record UpdateDocumentRequest(string TipoDocumento, string NumeroDocumento);

[ApiController]
[Route("api/profile")]
[Authorize]
public class ProfileController : ControllerBase
{
    private readonly IMemberProfileService _memberProfileService;
    private readonly IAuthService _authService;

    public ProfileController(IMemberProfileService memberProfileService, IAuthService authService)
    {
        _memberProfileService = memberProfileService;
        _authService = authService;
    }

    private int GetUserId()
    {
        return int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    }

    [HttpGet("me")]
    public async Task<IActionResult> GetMyProfile()
    {
        var userId = GetUserId();
        var profile = await _memberProfileService.GetProfileAsync(userId);

        if (profile == null) return this.NotFoundProblem("Perfil no encontrado.");
        return Ok(profile);
    }

    [HttpPatch("birth-date")]
    public async Task<IActionResult> UpdateBirthDate([FromBody] UpdateBirthDateRequest req)
    {
        var userId = GetUserId();
        var updated = await _memberProfileService.UpdateBirthDateAsync(userId, req.FechaNacimiento);
        if (!updated) return this.NotFoundProblem("Perfil no encontrado.");
        return Ok(new { message = "Fecha de nacimiento actualizada." });
    }

    /// <summary>Tema de la cuenta: "light", "dark" o "system" (seguir el claro u oscuro del dispositivo).</summary>
    [HttpPatch("preferences")]
    public async Task<IActionResult> UpdatePreferences([FromBody] UpdateThemePreferenceRequest req)
    {
        var userId = GetUserId();
        var updated = await _memberProfileService.UpdateThemePreferenceAsync(userId, req.PreferenciaTema);
        if (!updated) return this.NotFoundProblem("Perfil no encontrado.");
        // Se responde el valor guardado: antes se devolvía el texto recibido, con espacios y todo
        return Ok(new
        {
            message = "Preferencia de tema actualizada.",
            preferenciaTema = Sportify.Domain.Rules.SportifyCategoryRules.NormalizeThemePreference(req.PreferenciaTema)
        });
    }

    [HttpPatch("document")]
    public async Task<IActionResult> UpdateDocument([FromBody] UpdateDocumentRequest req)
    {
        var userId = GetUserId();
        var updated = await _memberProfileService.UpdateDocumentAsync(userId, req.TipoDocumento, req.NumeroDocumento);
        if (!updated) return this.NotFoundProblem("Perfil no encontrado.");
        return Ok(new { message = "Documento de identidad actualizado exitosamente." });
    }

    /// <summary>Cambia la contraseña. Las demás sesiones dejan de renovarse; la actual sigue con los tokens que devuelve.</summary>
    [HttpPost("change-password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest req)
    {
        var userId = GetUserId();
        var success = await _memberProfileService.ChangePasswordAsync(userId, req.CurrentPassword, req.NewPassword);

        if (!success)
            return this.BadRequestProblem("La contraseña actual es incorrecta o el usuario no existe.");

        var sesion = await _authService.IssueAsync(userId);
        Response.AppendSessionTokens(sesion);
        return Ok(new { message = "Contraseña actualizada exitosamente.", sesion });
    }
}
