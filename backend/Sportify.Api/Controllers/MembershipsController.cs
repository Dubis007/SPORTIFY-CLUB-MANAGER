using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sportify.Application.DTOs.Memberships;
using Sportify.Application.Interfaces;
using Sportify.Api.Errors;

namespace Sportify.Api.Controllers;

[ApiController]
[Route("api/memberships")]
[Authorize]
public class MembershipsController : ControllerBase
{
    private readonly IMembershipService _membershipService;

    public MembershipsController(IMembershipService membershipService)
    {
        _membershipService = membershipService;
    }

    [HttpGet("plans")]
    public async Task<IActionResult> GetPlans()
    {
        var plans = await _membershipService.GetPlansAsync();
        return Ok(plans);
    }

    [HttpGet]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin,CONTADOR")]
    public async Task<IActionResult> GetAll()
    {
        var memberships = await _membershipService.GetAllMembershipsAsync();
        return Ok(memberships);
    }

    [HttpGet("user/{userId:int}")]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin,MIEMBRO")]
    public async Task<IActionResult> GetByUser(int userId)
    {
        var isAdmin = User.IsInRole("SUPERADMIN") || User.IsInRole("ADMIN") || User.IsInRole("Admin");
        if (!isAdmin)
        {
            var claimId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
            if (!int.TryParse(claimId, out var currentUserId) || currentUserId != userId)
                return this.ForbiddenProblem("Solo puedes consultar tus propias membresías.");
        }

        var memberships = await _membershipService.GetMembershipsByUserAsync(userId);
        return Ok(memberships);
    }

    [HttpPost]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin,CONTADOR")]
    public async Task<IActionResult> Create([FromBody] CreateMembershipDto dto)
    {
        try
        {
            var membership = await _membershipService.CreateMembershipAsync(dto);
            return Ok(membership);
        }
        catch (InvalidOperationException ex)
        {
            return this.BadRequestProblem(ex.Message);
        }
        catch (KeyNotFoundException ex)
        {
            return this.NotFoundProblem(ex.Message);
        }
    }

    [HttpPatch("{id:int}/status")]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin,CONTADOR")]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateMembershipStatusDto dto)
    {
        var membership = await _membershipService.UpdateMembershipStatusAsync(id, dto);
        return Ok(membership);
    }

    /// <summary>
    /// Diagnóstico previo a la eliminación física: informa si la membresía está al día o cuánto debe en COP.
    /// </summary>
    [HttpGet("{id:int}/delete-check")]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin")]
    [ProducesResponseType(typeof(MembershipDeleteCheckDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDeleteCheck(int id)
    {
        var check = await _membershipService.GetDeleteCheckAsync(id);
        if (check is null) return this.NotFoundProblem("Membresía no encontrada.");
        return Ok(check);
    }

    /// <summary>
    /// Eliminación física definitiva de una membresía al día. Exclusivamente autorizada al rol ADMIN, dejando traza en AuditLog.
    /// </summary>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id)
    {
        var claimId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        int.TryParse(claimId, out var adminUserId);
        var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? User.FindFirstValue("email") ?? "admin@sportify.com";

        try
        {
            var deleted = await _membershipService.HardDeleteByAdminAsync(id, adminUserId, adminEmail);
            if (!deleted) return this.NotFoundProblem("Membresía no encontrada.");

            return NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return this.BadRequestProblem(ex.Message);
        }
    }
}
