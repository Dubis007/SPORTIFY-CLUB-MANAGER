using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Infrastructure.Persistence;

namespace Sportify.Infrastructure.Agents;

public record ResultadoVigilante(DateTime EjecutadoEn, int MembresiasRevisadas, int PagosRevisados, IReadOnlyList<AccionReactiva> Acciones);

/// <summary>
/// Ciclo percibir → decidir (reglas) → actuar del agente reactivo.
/// Lo usan el servicio en segundo plano y el endpoint de demostración.
/// </summary>
public class MembershipWatcher
{
    public const string NombreAgente = "VIGILANTE_MEMBRESIAS";

    private readonly SportifyDbContext _context;
    private readonly ILogger<MembershipWatcher> _logger;

    public MembershipWatcher(SportifyDbContext context, ILogger<MembershipWatcher> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<ResultadoVigilante> EjecutarCicloAsync(CancellationToken ct = default)
    {
        var ahora = DateTime.UtcNow;

        // 1. PERCIBIR (sensores: consultas a la BD)
        var membresias = await _context.Membresias.AsNoTracking()
            .Where(m => m.Estado == EstadoMembresia.ACTIVA)
            .Select(m => new MembresiaPercibida(m.Id, m.UsuarioId, m.Usuario.Nombre + " " + m.Usuario.Apellido, m.Estado, m.FechaFin))
            .ToListAsync(ct);

        var pagos = await _context.Pagos.AsNoTracking()
            .Where(p => p.Estado == EstadoPago.PENDIENTE)
            .Select(p => new PagoPercibido(p.Id, p.UsuarioId, p.Usuario.Nombre + " " + p.Usuario.Apellido, p.Estado, p.FechaPago, p.MontoCOP))
            .ToListAsync(ct);

        var avisados = (await _context.AgenteEventos.AsNoTracking()
                .Where(e => e.Agente == NombreAgente && e.EntidadId != null
                         && (e.Tipo == MembershipRules.TipoPorVencer || e.Tipo == MembershipRules.TipoPagoEstancado))
                .Select(e => new { e.Tipo, e.EntidadId })
                .ToListAsync(ct))
            .Select(e => (e.Tipo, e.EntidadId!.Value))
            .ToHashSet();

        // 2. DECIDIR (reglas condición → acción)
        var acciones = MembershipRules.Evaluar(membresias, pagos, ahora, avisados);

        // 3. ACTUAR (actuadores: cambiar el estado y registrar eventos)
        var idsVencer = acciones.Where(a => a.MarcarVencida).Select(a => a.EntidadId).ToList();
        if (idsVencer.Count > 0)
        {
            var aVencer = await _context.Membresias.Where(m => idsVencer.Contains(m.Id)).ToListAsync(ct);
            foreach (var m in aVencer)
            {
                m.Estado = EstadoMembresia.VENCIDA;
                m.ActualizadoEn = ahora;
            }
        }

        foreach (var a in acciones)
        {
            _context.AgenteEventos.Add(new AgenteEvento
            {
                Agente = NombreAgente,
                Tipo = a.Tipo,
                Entidad = a.Entidad,
                EntidadId = a.EntidadId,
                Mensaje = $"[{a.Regla}] {a.Mensaje}",
                CreadoEn = ahora,
            });
        }

        if (acciones.Count > 0) await _context.SaveChangesAsync(ct);

        _logger.LogInformation("Vigilante de membresías: {Membresias} membresías y {Pagos} pagos revisados, {Acciones} acciones.",
            membresias.Count, pagos.Count, acciones.Count);

        return new ResultadoVigilante(ahora, membresias.Count, pagos.Count, acciones);
    }
}

/// <summary>Ejecuta el vigilante automáticamente cada N minutos (Agents:MembershipWatcher:IntervalMinutes).</summary>
public class MembershipWatcherAgent : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<MembershipWatcherAgent> _logger;
    private readonly TimeSpan _intervalo;
    private readonly bool _habilitado;

    public MembershipWatcherAgent(IServiceScopeFactory scopeFactory, IConfiguration configuration, ILogger<MembershipWatcherAgent> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _intervalo = TimeSpan.FromMinutes(Math.Max(1, configuration.GetValue("Agents:MembershipWatcher:IntervalMinutes", 60)));
        _habilitado = configuration.GetValue("Agents:MembershipWatcher:Enabled", true);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_habilitado)
        {
            _logger.LogInformation("Vigilante de membresías deshabilitado por configuración.");
            return;
        }

        _logger.LogInformation("Vigilante de membresías iniciado: ciclo cada {Intervalo}.", _intervalo);
        using var timer = new PeriodicTimer(_intervalo);
        do
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var watcher = scope.ServiceProvider.GetRequiredService<MembershipWatcher>();
                await watcher.EjecutarCicloAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // Un fallo (p. ej. BD caída) no debe tumbar la API: se reintenta en el siguiente ciclo
                _logger.LogError(ex, "Error en el ciclo del vigilante de membresías.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
