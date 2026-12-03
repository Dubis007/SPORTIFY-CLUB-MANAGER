using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sportify.Application.DTOs.Audit;
using Sportify.Application.DTOs.Common;
using Sportify.Application.Interfaces;

namespace Sportify.Api.Controllers;

/// <summary>
/// Controlador del Log Global de Acciones por Rol. Visibilidad estrictamente exclusiva para ADMIN.
/// </summary>
[ApiController]
[Route("api/audit-logs")]
[Authorize(Roles = "SUPERADMIN,ADMIN,Admin")]
public class AuditLogsController : ControllerBase
{
    private readonly IAuditLogService _auditLogService;

    public AuditLogsController(IAuditLogService auditLogService)
    {
        _auditLogService = auditLogService;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<AuditLogDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] AuditLogFilterDto filter)
    {
        var logs = await _auditLogService.GetPagedAsync(filter);
        return Ok(logs);
    }
}
