using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sportify.Application.DTOs.Payments;
using Sportify.Application.Interfaces;
using Sportify.Domain.Time;
using Sportify.Api.Errors;

namespace Sportify.Api.Controllers;

/// <summary>
/// Controlador de Auditoría de Asistencias para Cobros y Liquidación Mensual (CONTADOR y ADMIN).
/// </summary>
[ApiController]
[Route("api/attendance-billing")]
[Authorize(Roles = "SUPERADMIN,CONTADOR,ADMIN,Admin")]
public class AttendanceBillingController : ControllerBase
{
    private readonly IAttendanceBillingService _service;

    public AttendanceBillingController(IAttendanceBillingService service)
    {
        _service = service;
    }

    /// <summary>
    /// Cruza el conteo de asistencias efectivas (PRESENTE + TARDE) del mes con el estado de liquidación de cobro:
    /// Completo (&gt;=16 asistencias, 100%), Medio Mes (&lt;=15 asistencias, 50%) o Caso Especial ((PrecioPlan/30)*días).
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetMonthlyAudit(
        [FromQuery, Range(2020, 2100, ErrorMessage = "El año debe estar entre 2020 y 2100.")] int? year = null,
        [FromQuery, Range(1, 12, ErrorMessage = "El mes debe estar entre 1 y 12.")] int? month = null,
        [FromQuery] string? search = null,
        [FromQuery] string? categoria = null,
        [FromQuery] int? usuarioId = null)
    {
        var now = ColombiaClock.Now;
        var targetYear = year ?? now.Year;
        var targetMonth = month ?? now.Month;

        var items = await _service.GetMonthlyAuditAsync(targetYear, targetMonth, search, categoria, usuarioId);
        return Ok(items);
    }

    /// <summary>
    /// Registra o actualiza la liquidación de cobro mensual de un miembro (Completo, Mitad o Caso Especial con observación obligatoria).
    /// </summary>
    [HttpPost("settle")]
    public async Task<IActionResult> Settle([FromBody] SettleMonthlyAttendanceDto dto)
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (!int.TryParse(userIdStr, out var userId))
            return this.UnauthorizedProblem();

        var settled = await _service.SettleMonthlyBillingAsync(userId, dto);
        return Ok(settled);
    }
}
