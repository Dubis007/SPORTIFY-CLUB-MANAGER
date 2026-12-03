using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sportify.Application.DTOs.Dashboard;
using Sportify.Application.Interfaces;

namespace Sportify.Api.Controllers;

/// <summary>Métricas para el dashboard ejecutivo y sincronización analítica con Microservicio 2 (:5102).</summary>
[ApiController]
[Route("api/dashboard")]
[Authorize]
public class DashboardController : ControllerBase
{
    private readonly IDashboardService _dashboardService;

    public DashboardController(IDashboardService dashboardService)
    {
        _dashboardService = dashboardService;
    }

    [HttpGet("stats")]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin")]
    [ProducesResponseType(typeof(DashboardStatsDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStats()
    {
        var stats = await _dashboardService.GetStatsAsync();
        return Ok(stats);
    }

    /// <summary>Detalle accionable de las alertas del dashboard (sin-asistencia, por-vencer, en-mora, pagos-pendientes).</summary>
    [HttpGet("alerts")]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin")]
    [ProducesResponseType(typeof(DashboardAlertsDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetAlertsDetail([FromQuery] string? tipo = null)
    {
        var detail = await _dashboardService.GetAlertsDetailAsync(tipo);
        return Ok(detail);
    }

    /// <summary>
    /// Incluye los ingresos del club: solo lo consultan administración y contabilidad (por el microservicio 2).
    /// Admite rango opcional startDate y endDate (YYYY-MM-DD, hora Colombia).
    /// </summary>
    [HttpGet("metrics")]
    [Authorize(Roles = "SUPERADMIN,ADMIN,CONTADOR")]
    [ProducesResponseType(typeof(DashboardLiveMetricsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetLiveMetrics(
        [FromQuery] DateOnly? startDate = null,
        [FromQuery] DateOnly? endDate = null)
    {
        var metrics = await _dashboardService.GetLiveMetricsAsync(startDate, endDate);
        return Ok(metrics);
    }
}
