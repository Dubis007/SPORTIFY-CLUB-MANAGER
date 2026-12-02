using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sportify.Application.Interfaces;
using Sportify.Api.Errors;

namespace Sportify.Api.Controllers;

/// <summary>
/// Controlador del Panel Unificado de Alertas In-App (Vencimientos 1 semana antes, Mora acumulable,
/// Toast de Cumpleaños de hoy + Calendario 7 días y actualización de documento provisional).
/// </summary>
[ApiController]
[Route("api/alerts")]
[Authorize]
public class AlertsController : ControllerBase
{
    private readonly IAlertsService _alertsService;

    public AlertsController(IAlertsService alertsService)
    {
        _alertsService = alertsService;
    }

    [HttpGet]
    public async Task<IActionResult> GetMyAlertsPanel()
    {
        var userIdStr = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        if (!int.TryParse(userIdStr, out var userId))
            return this.UnauthorizedProblem();

        var role = User.FindFirstValue(ClaimTypes.Role)
                ?? User.FindFirstValue("role")
                ?? "MIEMBRO";

        var panel = await _alertsService.GetAlertsPanelAsync(userId, role);
        return Ok(panel);
    }
}
