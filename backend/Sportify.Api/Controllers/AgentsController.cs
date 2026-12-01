using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sportify.Infrastructure.Agents;
using Sportify.Infrastructure.Persistence;

namespace Sportify.Api.Controllers;

public record AnalizarRetencionRequest(string? Meta);

/// <summary>
/// Agentes inteligentes de Sportify:
/// 1) Vigilante de membresías (reactivo, automático en segundo plano; aquí se puede forzar un ciclo).
/// 2) Asesor de retención (deliberativo con ciclo ReAct; sus propuestas requieren aprobación).
/// </summary>
[ApiController]
[Route("api/agents")]
[Authorize(Roles = "ADMIN")]
public class AgentsController : ControllerBase
{
    private readonly SportifyDbContext _context;

    public AgentsController(SportifyDbContext context)
    {
        _context = context;
    }

    /// <summary>Estado de los agentes (para la página de administración).</summary>
    [HttpGet("status")]
    public IActionResult Status([FromServices] RetentionAdvisorAgent asesor, [FromServices] IConfiguration config) => Ok(new
    {
        vigilante = new
        {
            nombre = MembershipWatcher.NombreAgente,
            tipo = "Reactivo simple",
            intervaloMinutos = config.GetValue("Agents:MembershipWatcher:IntervalMinutes", 60),
            habilitado = config.GetValue("Agents:MembershipWatcher:Enabled", true),
        },
        asesor = new
        {
            nombre = RetentionAdvisorAgent.NombreAgente,
            tipo = "Deliberativo (ReAct)",
            modo = asesor.TieneLlm ? "llm" : "simulado",
            modelo = asesor.TieneLlm ? RetentionAdvisorAgent.Modelo : null,
        },
    });

    [HttpPost("membership-watcher/run")]
    public async Task<IActionResult> RunWatcher([FromServices] MembershipWatcher watcher, CancellationToken ct)
        => Ok(await watcher.EjecutarCicloAsync(ct));

    /// <summary>
    /// Crea o reinicia miembros ficticios (demo.*@sportify.com) con membresías vencidas, por vencer, pagos
    /// rechazados o estancados y asistencias variadas, para que los dos agentes tengan casos que mostrar.
    /// </summary>
    [HttpPost("demo-data")]
    public async Task<IActionResult> LoadDemoData([FromServices] DemoDataSeeder seeder, CancellationToken ct)
        => Ok(await seeder.CargarAsync(ct));

    [HttpGet("events")]
    public async Task<IActionResult> GetEvents([FromQuery] string? agente, [FromQuery] int limite = 50, CancellationToken ct = default)
    {
        var query = _context.AgenteEventos.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(agente)) query = query.Where(e => e.Agente == agente);
        var eventos = await query.OrderByDescending(e => e.Id).Take(Math.Clamp(limite, 1, 200)).ToListAsync(ct);
        return Ok(eventos);
    }

    [HttpPost("retention/analyze")]
    public async Task<IActionResult> Analyze([FromBody] AnalizarRetencionRequest? request, [FromServices] RetentionAdvisorAgent asesor, CancellationToken ct)
        => Ok(await asesor.AnalizarAsync(request?.Meta, ct));

    [HttpGet("proposals")]
    public async Task<IActionResult> GetProposals([FromQuery] string? estado, CancellationToken ct)
    {
        var query = _context.PropuestasAgente.AsNoTracking().Include(p => p.Usuario).AsQueryable();
        if (!string.IsNullOrWhiteSpace(estado)) query = query.Where(p => p.Estado == estado);
        var propuestas = await query.OrderByDescending(p => p.Id).Take(100).ToListAsync(ct);
        return Ok(propuestas.Select(RetentionTools.ToDto));
    }

    [HttpPost("proposals/{id:int}/approve")]
    public Task<IActionResult> Approve(int id, [FromServices] RetentionAdvisorAgent asesor, CancellationToken ct) => Decidir(id, true, asesor, ct);

    [HttpPost("proposals/{id:int}/reject")]
    public Task<IActionResult> Reject(int id, [FromServices] RetentionAdvisorAgent asesor, CancellationToken ct) => Decidir(id, false, asesor, ct);

    private async Task<IActionResult> Decidir(int id, bool aprobar, RetentionAdvisorAgent asesor, CancellationToken ct)
    {
        var adminId = int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid) ? uid : 0;
        try
        {
            return Ok(await asesor.DecidirAsync(id, aprobar, adminId, ct));
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
    }
}
