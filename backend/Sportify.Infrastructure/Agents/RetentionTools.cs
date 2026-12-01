using Microsoft.EntityFrameworkCore;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Infrastructure.Persistence;

namespace Sportify.Infrastructure.Agents;

public record MiembroPorVencer(int UsuarioId, string Nombre, int MembresiaId, string Plan, string Estado, DateTime FechaFin, int DiasRestantes);
public record ResumenAsistencia(int UsuarioId, int Dias, int SesionesRegistradas, int Presentes, DateTime? UltimaAsistencia);
public record ResumenPagos(int UsuarioId, int Aprobados, int Rechazados, int Pendientes, DateTime? UltimoPago, decimal? UltimoMontoCOP);
public record PropuestaDto(int Id, int UsuarioId, string Usuario, int? MembresiaId, string Accion, string Prioridad, string Justificacion, string Modo, string Estado, DateTime CreadoEn, DateTime? DecididoEn);

/// <summary>
/// "Herramientas" del asesor de retención: sus sensores (lectura) y su único actuador (proponer).
/// Las usan igual el modo LLM (Claude decide cuándo llamarlas) y el modo simulado (RulePlanner).
/// Guardrail: nunca devuelven correos, contraseñas ni otros datos personales; solo id, nombre y cifras.
/// </summary>
public class RetentionTools
{
    public static readonly string[] AccionesPermitidas = ["CONTACTAR", "EXTENDER_GRACIA_7_DIAS", "OFRECER_CAMBIO_PLAN"];
    public static readonly string[] PrioridadesPermitidas = ["ALTA", "MEDIA", "BAJA"];

    private readonly SportifyDbContext _context;

    public RetentionTools(SportifyDbContext context)
    {
        _context = context;
    }

    /// <summary>Membresías ACTIVAS que vencen en los próximos <paramref name="dias"/> días o VENCIDAS hace 7 días o menos.</summary>
    public async Task<List<MiembroPorVencer>> ListarMembresiasPorVencerAsync(int dias, CancellationToken ct = default)
    {
        dias = Math.Clamp(dias, 1, 30);
        var ahora = DateTime.UtcNow;
        var limite = ahora.AddDays(dias);
        var vencidasDesde = ahora.AddDays(-7);

        var lista = await _context.Membresias.AsNoTracking()
            .Where(m => (m.Estado == EstadoMembresia.ACTIVA && m.FechaFin <= limite)
                     || (m.Estado == EstadoMembresia.VENCIDA && m.FechaFin >= vencidasDesde))
            .OrderBy(m => m.FechaFin)
            .Select(m => new { m.UsuarioId, Nombre = m.Usuario.Nombre + " " + m.Usuario.Apellido, m.Id, Plan = m.PlanMembresia.Nombre, m.Estado, m.FechaFin })
            .Take(25)
            .ToListAsync(ct);

        return lista.Select(m => new MiembroPorVencer(m.UsuarioId, m.Nombre, m.Id, m.Plan, m.Estado.ToString(), m.FechaFin,
                (int)Math.Ceiling((m.FechaFin - ahora).TotalDays)))
            .ToList();
    }

    public async Task<ResumenAsistencia> HistorialAsistenciaAsync(int usuarioId, int dias, CancellationToken ct = default)
    {
        dias = Math.Clamp(dias, 7, 90);
        var desde = DateTime.UtcNow.AddDays(-dias);
        var asistencias = await _context.Asistencias.AsNoTracking()
            .Where(a => a.UsuarioId == usuarioId && a.FechaRegistro >= desde)
            .Select(a => new { a.Presente, a.FechaRegistro })
            .ToListAsync(ct);

        return new ResumenAsistencia(usuarioId, dias, asistencias.Count, asistencias.Count(a => a.Presente),
            asistencias.Where(a => a.Presente).Select(a => (DateTime?)a.FechaRegistro).DefaultIfEmpty().Max());
    }

    public async Task<ResumenPagos> HistorialPagosAsync(int usuarioId, CancellationToken ct = default)
    {
        var pagos = await _context.Pagos.AsNoTracking()
            .Where(p => p.UsuarioId == usuarioId)
            .Select(p => new { p.Estado, p.FechaPago, p.MontoCOP })
            .ToListAsync(ct);

        var ultimo = pagos.OrderByDescending(p => p.FechaPago).FirstOrDefault();
        return new ResumenPagos(usuarioId,
            pagos.Count(p => p.Estado == EstadoPago.APROBADO),
            pagos.Count(p => p.Estado == EstadoPago.RECHAZADO),
            pagos.Count(p => p.Estado == EstadoPago.PENDIENTE),
            ultimo?.FechaPago, ultimo?.MontoCOP);
    }

    /// <summary>
    /// Único actuador del agente: REGISTRA una propuesta pendiente de aprobación. No ejecuta nada.
    /// Guardrail: valida acción, prioridad y usuario; no duplica propuestas pendientes iguales.
    /// </summary>
    public async Task<(PropuestaDto? Propuesta, string? Error)> ProponerAccionAsync(
        int usuarioId, string accion, string prioridad, string justificacion, string modo, CancellationToken ct = default)
    {
        accion = (accion ?? string.Empty).Trim().ToUpperInvariant();
        prioridad = (prioridad ?? string.Empty).Trim().ToUpperInvariant();
        justificacion = (justificacion ?? string.Empty).Trim();

        if (!AccionesPermitidas.Contains(accion))
            return (null, $"Acción no permitida: '{accion}'. Use una de: {string.Join(", ", AccionesPermitidas)}.");
        if (!PrioridadesPermitidas.Contains(prioridad))
            return (null, $"Prioridad no permitida: '{prioridad}'. Use una de: {string.Join(", ", PrioridadesPermitidas)}.");
        if (justificacion.Length == 0)
            return (null, "La justificación es obligatoria.");
        if (justificacion.Length > 1000) justificacion = justificacion[..1000];

        var usuario = await _context.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.Id == usuarioId, ct);
        if (usuario == null) return (null, $"No existe el usuario {usuarioId}.");

        var existente = await _context.PropuestasAgente.Include(p => p.Usuario)
            .FirstOrDefaultAsync(p => p.UsuarioId == usuarioId && p.Accion == accion && p.Estado == "PENDIENTE_APROBACION", ct);
        if (existente != null) return (ToDto(existente), null);

        var membresiaId = await _context.Membresias.AsNoTracking()
            .Where(m => m.UsuarioId == usuarioId)
            .OrderByDescending(m => m.FechaFin)
            .Select(m => (int?)m.Id)
            .FirstOrDefaultAsync(ct);

        var propuesta = new PropuestaAgente
        {
            UsuarioId = usuarioId,
            MembresiaId = membresiaId,
            Accion = accion,
            Prioridad = prioridad,
            Justificacion = justificacion,
            Modo = modo,
            Estado = "PENDIENTE_APROBACION",
            CreadoEn = DateTime.UtcNow,
        };
        _context.PropuestasAgente.Add(propuesta);
        await _context.SaveChangesAsync(ct);
        propuesta.Usuario = usuario;
        return (ToDto(propuesta), null);
    }

    public static PropuestaDto ToDto(PropuestaAgente p) => new(
        p.Id, p.UsuarioId, p.Usuario is null ? string.Empty : $"{p.Usuario.Nombre} {p.Usuario.Apellido}",
        p.MembresiaId, p.Accion, p.Prioridad, p.Justificacion, p.Modo, p.Estado, p.CreadoEn, p.DecididoEn);
}
