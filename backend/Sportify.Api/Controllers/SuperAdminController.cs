using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sportify.Api.Errors;
using Sportify.Api.Middlewares;
using Sportify.Application.DTOs.SuperAdmin;
using Sportify.Application.Interfaces;

namespace Sportify.Api.Controllers;

/// <summary>
/// Consola de administración SaaS global (exclusiva del rol <c>SUPERADMIN</c>):
/// aprovisionamiento de clubes con sus sedes oficiales, control de licencias, suspensión/reactivación en cascada
/// e inspección o soporte de cuentas administradoras.
/// </summary>
[ApiController]
[Route("api/superadmin")]
[Authorize(Roles = "SUPERADMIN")]
public sealed class SuperAdminController : ControllerBase
{
    private readonly ISuperAdminService _superAdminService;

    public SuperAdminController(ISuperAdminService superAdminService)
    {
        _superAdminService = superAdminService;
    }

    [HttpGet("overview")]
    [ProducesResponseType(typeof(SuperAdminPlatformOverviewDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOverview()
    {
        var overview = await _superAdminService.GetOverviewAsync();
        return Ok(overview);
    }

    [HttpGet("clubs/{clubId:int}")]
    [ProducesResponseType(typeof(ClubDetailedInspectionDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetClubInspection(int clubId)
    {
        var detail = await _superAdminService.GetClubInspectionAsync(clubId);
        if (detail is null)
            return this.NotFoundProblem($"El club con Id={clubId} no existe.");
        return Ok(detail);
    }

    [HttpPost("clubs")]
    [ProducesResponseType(typeof(ClubLicenseSummaryDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateClub([FromBody] CreateClubDto dto)
    {
        var created = await _superAdminService.CreateClubAsync(dto);
        HttpContext.Items[GlobalAuditMiddleware.ClubIdItemKey] = created.Id;
        HttpContext.Items[GlobalAuditMiddleware.ActionItemKey] = "CREATE_CLUB";
        HttpContext.Items[GlobalAuditMiddleware.DetailItemKey] =
            $"Alta de club '{created.Nombre}' (código: {created.Codigo}, plan: {created.PlanLicencia}) con sedes oficiales ESCUELA y CLUB.";
        return CreatedAtAction(nameof(GetClubInspection), new { clubId = created.Id }, created);
    }

    [HttpPut("clubs/{clubId:int}")]
    [ProducesResponseType(typeof(ClubLicenseSummaryDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateClub(int clubId, [FromBody] UpdateClubLicenseDto dto)
    {
        HttpContext.Items[GlobalAuditMiddleware.ClubIdItemKey] = clubId;
        var updated = await _superAdminService.UpdateClubAsync(clubId, dto);
        return Ok(updated);
    }

    [HttpPatch("clubs/{clubId:int}/status")]
    [ProducesResponseType(typeof(ClubCascadeStatusResultDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> SetClubCascadeStatus(int clubId, [FromBody] SetClubCascadeStatusDto dto)
    {
        var result = await _superAdminService.SetClubCascadeStatusAsync(clubId, dto);
        HttpContext.Items[GlobalAuditMiddleware.ClubIdItemKey] = clubId;
        HttpContext.Items[GlobalAuditMiddleware.ActionItemKey] = result.Activo ? "ACTIVATE_CLUB_CASCADE" : "SUSPEND_CLUB_CASCADE";
        HttpContext.Items[GlobalAuditMiddleware.DetailItemKey] = result.Mensaje;
        return Ok(result);
    }

    [HttpPost("clubs/{clubId:int}/admins")]
    [ProducesResponseType(typeof(ClubAdminAccountDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateClubAdmin(int clubId, [FromBody] CreateClubAdminDto dto)
    {
        HttpContext.Items[GlobalAuditMiddleware.ClubIdItemKey] = clubId;
        var created = await _superAdminService.CreateClubAdminAsync(clubId, dto);
        return StatusCode(StatusCodes.Status201Created, created);
    }

    [HttpPatch("clubs/{clubId:int}/admins/{adminId:int}/status")]
    [ProducesResponseType(typeof(ClubAdminAccountDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> SetClubAdminStatus(
        int clubId,
        int adminId,
        [FromBody] SetClubAdminStatusDto dto)
    {
        HttpContext.Items[GlobalAuditMiddleware.ClubIdItemKey] = clubId;
        HttpContext.Items[GlobalAuditMiddleware.ActionItemKey] = dto.Activo ? "ACTIVATE_ADMIN" : "DEACTIVATE_ADMIN";
        var updated = await _superAdminService.SetClubAdminStatusAsync(clubId, adminId, dto);
        return Ok(updated);
    }

    [HttpPost("clubs/{clubId:int}/admins/{adminId:int}/reset-password")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<IActionResult> ResetClubAdminPassword(
        int clubId,
        int adminId,
        [FromBody] ResetClubAdminPasswordDto dto)
    {
        HttpContext.Items[GlobalAuditMiddleware.ClubIdItemKey] = clubId;
        HttpContext.Items[GlobalAuditMiddleware.ActionItemKey] = "RESET_CLUB_ADMIN_PASSWORD";
        await _superAdminService.ResetClubAdminPasswordAsync(clubId, adminId, dto);
        return Ok(new { message = "Contraseña del administrador actualizada correctamente." });
    }

    [HttpGet("license-payments")]
    [ProducesResponseType(typeof(IReadOnlyList<LicensePaymentDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetLicensePayments([FromQuery] int? clubId = null)
    {
        var items = await _superAdminService.GetLicensePaymentsAsync(clubId);
        return Ok(items);
    }

    [HttpPost("clubs/{clubId:int}/license-payments")]
    [ProducesResponseType(typeof(LicensePaymentDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> RegisterLicensePayment(
        int clubId,
        [FromBody] RegisterLicensePaymentDto dto)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        var userId = int.TryParse(userIdStr, out var parsed) ? parsed : 0;
        var email = User.FindFirstValue(ClaimTypes.Email) ?? User.FindFirstValue("email") ?? "SUPERADMIN";

        var payment = await _superAdminService.RegisterLicensePaymentAsync(clubId, dto, userId, email);
        HttpContext.Items[GlobalAuditMiddleware.ClubIdItemKey] = clubId;
        HttpContext.Items[GlobalAuditMiddleware.ActionItemKey] = "REGISTER_SAAS_LICENSE_PAYMENT";
        HttpContext.Items[GlobalAuditMiddleware.DetailItemKey] =
            $"Pago de licencia SaaS registrado para '{payment.ClubNombre}' por ${payment.MontoCOP:N0} COP ({payment.PeriodoCubierto}), nueva vigencia hasta {payment.NuevaFechaVencimiento:yyyy-MM-dd}.";
        return StatusCode(StatusCodes.Status201Created, payment);
    }
}
