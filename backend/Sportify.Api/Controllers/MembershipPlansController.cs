using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sportify.Api.Middlewares;
using Sportify.Application.DTOs.MembershipPlans;
using Sportify.Application.Interfaces;
using Sportify.Api.Errors;

namespace Sportify.Api.Controllers;

[ApiController]
[Route("api/plans")]
[Authorize]
public class MembershipPlansController : ControllerBase
{
    private readonly IMembershipPlanService _planService;

    public MembershipPlansController(IMembershipPlanService planService)
    {
        _planService = planService;
    }

    /// <summary>
    /// Lista los planes con sesión obligatoria. El administrador recibe todos (activos e inactivos) junto con cuántas
    /// membresías usan cada uno; el resto de roles autenticados recibe únicamente los planes activos.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetAll()
    {
        var esAdmin = User.IsInRole("SUPERADMIN") || User.IsInRole("ADMIN") || User.IsInRole("Admin");
        var planes = esAdmin ? await _planService.GetAllWithUsageAsync() : await _planService.GetAllAsync();
        return Ok(planes);
    }

    [HttpPost]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin")]
    public async Task<IActionResult> Create([FromBody] SaveMembershipPlanDto dto)
    {
        var result = await _planService.CreateAsync(dto);
        return Ok(result);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin")]
    public async Task<IActionResult> Update(int id, [FromBody] SaveMembershipPlanDto dto)
    {
        var result = await _planService.UpdateAsync(id, dto);
        if (result == null) return this.NotFoundProblem("Plan no encontrado.");
        return Ok(result);
    }

    /// <summary>Activa o desactiva un plan. Siempre queda al menos uno activo para asignar membresías.</summary>
    [HttpPatch("{id:int}/status")]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SetStatus(int id, [FromBody] bool activo)
    {
        HttpContext.Items[GlobalAuditMiddleware.ActionItemKey] = activo ? "ACTIVATE" : "DEACTIVATE";
        if (!await _planService.SetStatusAsync(id, activo)) return this.NotFoundProblem("Plan no encontrado.");
        return NoContent();
    }

    /// <summary>
    /// Elimina un plan que ninguna membresía usa, si queda otro activo. Un plan con membresías solo se desactiva.
    /// </summary>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id)
    {
        if (!await _planService.DeleteAsync(id)) return this.NotFoundProblem("Plan no encontrado.");
        return NoContent();
    }
}
