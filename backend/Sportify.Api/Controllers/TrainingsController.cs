using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sportify.Application.DTOs.Trainings;
using Sportify.Application.Interfaces;
using Sportify.Domain.Time;
using Sportify.Api.Errors;

namespace Sportify.Api.Controllers;

[ApiController]
[Route("api/trainings")]
[Authorize]
public class TrainingsController : ControllerBase
{
    private readonly ITrainingService _trainingService;

    public TrainingsController(ITrainingService trainingService)
    {
        _trainingService = trainingService;
    }

    private (int? UserId, string Role) GetRequesterContext()
    {
        var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        int? userId = int.TryParse(claim, out var uid) ? uid : null;
        var role = User.FindFirst(ClaimTypes.Role)?.Value ?? User.FindFirst("role")?.Value ?? string.Empty;
        return (userId, role);
    }

    private int? GetActingCoachId()
    {
        if (User.IsInRole("SUPERADMIN") || User.IsInRole("ADMIN") || User.IsInRole("Admin")) return null;

        var claim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        if (!int.TryParse(claim, out var userId))
            throw new UnauthorizedAccessException("No fue posible identificar al usuario de la sesión.");

        return userId;
    }

    /// <summary>
    /// Lista sesiones de entrenamiento filtradas según el rol (ADMIN ve todo el mes, ENTRENADOR las suyas, MIEMBRO las de su categoría).
    /// Con onlyUpcoming=true devuelve solo sesiones cuya FechaFin no ha pasado (incluyendo sesiones en curso).
    /// </summary>
    [HttpGet]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin,ENTRENADOR,MIEMBRO")]
    public async Task<IActionResult> GetAll(
        [FromQuery] int? year = null,
        [FromQuery] int? month = null,
        [FromQuery] string? categoria = null,
        [FromQuery] bool onlyUpcoming = false)
    {
        var (userId, role) = GetRequesterContext();
        var trainings = await _trainingService.GetAllAsync(userId, role, year, month, categoria, onlyUpcoming);
        return Ok(trainings);
    }

    [HttpGet("form-options")]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin,ENTRENADOR")]
    public async Task<IActionResult> GetFormOptions()
    {
        var options = await _trainingService.GetFormOptionsAsync(GetActingCoachId());
        return Ok(options);
    }

    [HttpPost]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin,ENTRENADOR")]
    public async Task<IActionResult> Create([FromBody] SaveTrainingDto dto)
    {
        var created = await _trainingService.CreateAsync(dto, GetActingCoachId());
        return CreatedAtAction(nameof(GetAll), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin,ENTRENADOR")]
    public async Task<IActionResult> Update(int id, [FromBody] SaveTrainingDto dto)
    {
        var existing = await _trainingService.UpdateAsync(id, dto, GetActingCoachId());
        if (existing == null) return this.NotFoundProblem("Entrenamiento no encontrado.");

        return Ok(existing);
    }

    [HttpDelete("{id:int}")]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin,ENTRENADOR")]
    public async Task<IActionResult> Delete(int id)
    {
        var deleted = await _trainingService.DeleteAsync(id);
        if (!deleted) return this.NotFoundProblem("Entrenamiento no encontrado.");

        return NoContent();
    }

    [HttpPatch("{id:int}/close")]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin,ENTRENADOR")]
    public async Task<IActionResult> CloseTraining(int id)
    {
        var existing = await _trainingService.CloseTrainingAsync(id);
        if (existing == null) return this.NotFoundProblem("Entrenamiento no encontrado.");

        return Ok(existing);
    }

    /// <summary>
    /// Obtiene la planilla de asistencia filtrable por una o múltiples categorías (ej. ?categorias=MENORES,TRANSICION) y/o edad.
    /// </summary>
    [HttpGet("{id:int}/attendance")]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin,ENTRENADOR,CONTADOR")]
    public async Task<IActionResult> GetAttendance(
        int id,
        [FromQuery] string? categorias = null,
        [FromQuery] int? edad = null)
    {
        var miembros = await _trainingService.GetAttendanceAsync(id, categorias, edad);
        return Ok(miembros);
    }

    /// <summary>
    /// Descarga en PDF la planilla de asistencia de un entrenamiento (completa o filtrada por categorías, ej. solo menores, transición y mayores).
    /// </summary>
    [HttpGet("{id:int}/attendance/pdf")]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin,ENTRENADOR,CONTADOR")]
    public async Task<IActionResult> DownloadAttendancePdf(
        int id,
        [FromQuery] string? categorias = null,
        [FromQuery] int? edad = null)
    {
        var pdfBytes = await _trainingService.GenerateAttendanceSheetPdfAsync(id, categorias, edad);
        if (pdfBytes is null) return this.NotFoundProblem("Entrenamiento no encontrado.");

        var suffix = string.IsNullOrWhiteSpace(categorias) ? "completa" : categorias.Replace(',', '_').ToLowerInvariant();
        return File(pdfBytes, "application/pdf", $"planilla_asistencia_{id}_{suffix}.pdf");
    }

    /// <summary>
    /// Busca y resume las asistencias del mes por deportista (ej. buscar "camilo" en noviembre y ver sus 15 asistencias).
    /// </summary>
    [HttpGet("attendance-summary")]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin,ENTRENADOR,CONTADOR,MIEMBRO")]
    public async Task<IActionResult> SearchMonthlyAttendance(
        [FromQuery] int? year = null,
        [FromQuery] int? month = null,
        [FromQuery] string? search = null,
        [FromQuery] string? categoria = null,
        [FromQuery] int? usuarioId = null)
    {
        var (currentUserId, role) = GetRequesterContext();
        var now = ColombiaClock.Now;
        var targetYear = year ?? now.Year;
        var targetMonth = month ?? now.Month;

        // Si quien consulta es MIEMBRO, solo puede consultar su propio resumen de asistencias
        var effectiveUserId = string.Equals(role, "MIEMBRO", StringComparison.OrdinalIgnoreCase)
            ? currentUserId
            : usuarioId;

        var summary = await _trainingService.SearchMonthlyAttendanceAsync(
            targetYear,
            targetMonth,
            search,
            categoria,
            effectiveUserId);

        return Ok(summary);
    }

    [HttpPost("{id:int}/attendance")]
    [Authorize(Roles = "SUPERADMIN,ADMIN,Admin,ENTRENADOR")]
    public async Task<IActionResult> MarkAttendance(int id, [FromBody] MarkAttendanceDto dto)
    {
        var result = await _trainingService.MarkAttendanceAsync(id, dto.UsuarioId, dto.Estado, dto.Observaciones);
        if (!result.IsSuccess) return this.BadRequestProblem(result.ErrorMessage!);

        return Ok(new { message = "Asistencia registrada correctamente." });
    }
}
