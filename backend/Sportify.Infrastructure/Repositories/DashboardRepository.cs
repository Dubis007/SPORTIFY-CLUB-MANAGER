using Microsoft.EntityFrameworkCore;
using Sportify.Application.Interfaces;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Infrastructure.Persistence;

namespace Sportify.Infrastructure.Repositories;

public class DashboardRepository : IDashboardRepository
{
    private readonly SportifyDbContext _context;

    public DashboardRepository(SportifyDbContext context)
    {
        _context = context;
    }

    public Task<int> CountActiveUsersAsync()
    {
        return _context.Usuarios.CountAsync(u => u.Activo);
    }

    public Task<int> CountActiveSportMembersAsync()
    {
        return _context.Usuarios.CountAsync(u =>
            u.Activo && u.UsuarioRoles.Any(ur => ur.Rol.Nombre == "MIEMBRO"));
    }

    public Task<int> CountActiveMembersWithoutAttendanceSinceAsync(DateTime desde) =>
        ActiveMembersWithoutAttendanceSince(_context, desde).CountAsync();

    /// <summary>Por la fecha del entrenamiento no eliminado: una planilla vieja que se llena hoy no es una asistencia de hoy.</summary>
    public static IQueryable<Usuario> ActiveMembersWithoutAttendanceSince(SportifyDbContext context, DateTime desde) =>
        context.Usuarios.Where(u =>
            u.Activo &&
            u.UsuarioRoles.Any(ur => ur.Rol.Nombre == "MIEMBRO") &&
            !u.Asistencias.Any(a => a.Presente && a.Entrenamiento.EliminadoEn == null && a.Entrenamiento.FechaHora >= desde));

    public async Task<IReadOnlyList<(Usuario Usuario, DateTime? UltimaAsistencia)>> GetActiveMembersWithoutAttendanceSinceAsync(DateTime desde)
    {
        var rows = await ActiveMembersWithoutAttendanceSince(_context, desde)
            .AsNoTracking()
            .Include(u => u.Sede)
            .Select(u => new
            {
                Usuario = u,
                UltimaAsistencia = u.Asistencias
                    .Where(a => a.Presente && a.Entrenamiento.EliminadoEn == null)
                    .OrderByDescending(a => a.Entrenamiento.FechaHora)
                    .Select(a => (DateTime?)a.Entrenamiento.FechaHora)
                    .FirstOrDefault()
            })
            .OrderBy(x => x.UltimaAsistencia)
            .ThenBy(x => x.Usuario.Nombre)
            .ToListAsync();

        return rows.Select(r => (r.Usuario, r.UltimaAsistencia)).ToList();
    }

    public async Task<IReadOnlyList<Membresia>> GetActiveMembersMembershipsAsync()
    {
        return await _context.Membresias
            .AsNoTracking()
            .Include(m => m.Usuario)
            .Include(m => m.PlanMembresia)
            .Where(m => m.Usuario.Activo && m.Usuario.UsuarioRoles.Any(ur => ur.Rol.Nombre == "MIEMBRO"))
            .ToListAsync();
    }

    public async Task<IReadOnlyList<LiquidacionMensual>> GetActiveMembersSettlementsAsync()
    {
        return await _context.LiquidacionesMensuales
            .AsNoTracking()
            .Where(l => l.Usuario.Activo && l.Usuario.UsuarioRoles.Any(ur => ur.Rol.Nombre == "MIEMBRO"))
            .ToListAsync();
    }

    public Task<int> CountPaymentsByStatusAsync(EstadoPago estado, DateTime? desde = null, DateTime? hastaExclusivo = null)
    {
        var query = _context.Pagos.AsNoTracking().Where(p => p.Estado == estado);
        if (desde.HasValue)
            query = query.Where(p => p.FechaPago >= desde.Value);
        if (hastaExclusivo.HasValue)
            query = query.Where(p => p.FechaPago < hastaExclusivo.Value);
        return query.CountAsync();
    }

    public async Task<decimal> SumPaymentsByStatusAsync(EstadoPago estado, DateTime? desde = null, DateTime? hastaExclusivo = null)
    {
        var query = _context.Pagos.AsNoTracking().Where(p => p.Estado == estado);
        if (desde.HasValue)
            query = query.Where(p => p.FechaPago >= desde.Value);
        if (hastaExclusivo.HasValue)
            query = query.Where(p => p.FechaPago < hastaExclusivo.Value);
        return await query.SumAsync(p => (decimal?)p.MontoCOP) ?? 0m;
    }

    public async Task<IReadOnlyList<Pago>> GetPendingPaymentsForReviewAsync()
    {
        return await _context.Pagos
            .AsNoTracking()
            .Include(p => p.Usuario)
            .Include(p => p.Comprobante)
            .Where(p => p.Estado == EstadoPago.PENDIENTE)
            .OrderByDescending(p => p.FechaPago)
            .ThenByDescending(p => p.Id)
            .ToListAsync();
    }

    /// <summary>Pagos APROBADO reales dentro de la ventana de fechas en hora de Colombia (sin borrados lógicos).</summary>
    public static IQueryable<Pago> ApprovedPaymentsInRange(
        SportifyDbContext context,
        DateTime? desde = null,
        DateTime? hastaExclusivo = null)
    {
        var query = context.Pagos.AsNoTracking().Where(p => p.Estado == EstadoPago.APROBADO);
        if (desde.HasValue)
            query = query.Where(p => p.FechaPago >= desde.Value);
        if (hastaExclusivo.HasValue)
            query = query.Where(p => p.FechaPago < hastaExclusivo.Value);
        return query;
    }

    public async Task<decimal> SumApprovedPaymentsSinceAsync(DateTime desde, DateTime? hastaExclusivo = null)
    {
        return await ApprovedPaymentsInRange(_context, desde, hastaExclusivo)
            .SumAsync(p => (decimal?)p.MontoCOP) ?? 0m;
    }

    public async Task<decimal> SumAllApprovedPaymentsAsync(DateTime? desde = null, DateTime? hastaExclusivo = null)
    {
        return await ApprovedPaymentsInRange(_context, desde, hastaExclusivo)
            .SumAsync(p => (decimal?)p.MontoCOP) ?? 0m;
    }

    public Task<int> CountScheduledTrainingsAsync(DateTime desde)
    {
        return _context.Entrenamientos.CountAsync(e =>
            e.EliminadoEn == null &&
            e.Estado != "CERRADO" &&
            e.FechaFin >= desde);
    }

    public Task<int> CountActiveCompetitionsAsync(DateTime desde)
    {
        return _context.Competencias.CountAsync(c =>
            c.EliminadoEn == null &&
            c.FechaFin >= desde);
    }

    public async Task<(int PresentCount, int TotalCount)> GetAttendanceTotalsAsync(DateTime? desde = null, DateTime? hastaExclusivo = null)
    {
        var query = _context.Asistencias
            .AsNoTracking()
            .Where(a => a.Entrenamiento.EliminadoEn == null);
        if (desde.HasValue)
            query = query.Where(a => a.Entrenamiento.FechaHora >= desde.Value);
        if (hastaExclusivo.HasValue)
            query = query.Where(a => a.Entrenamiento.FechaHora < hastaExclusivo.Value);

        var total = await query.CountAsync();
        if (total == 0)
        {
            return (0, 0);
        }

        var present = await query.CountAsync(a => a.Presente);
        return (present, total);
    }

    public async Task<IReadOnlyList<(int Year, int Month, decimal TotalCOP)>> GetMonthlyApprovedPaymentsSinceAsync(
        DateTime desde,
        DateTime? hastaExclusivo = null)
    {
        var rows = await ApprovedPaymentsInRange(_context, desde, hastaExclusivo)
            .GroupBy(p => new { p.FechaPago.Year, p.FechaPago.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Total = g.Sum(p => p.MontoCOP) })
            .OrderBy(g => g.Year)
            .ThenBy(g => g.Month)
            .ToListAsync();

        return rows.Select(r => (r.Year, r.Month, r.Total)).ToList();
    }

    public async Task<IReadOnlyList<(int Year, int Month, int Count)>> GetMonthlyNewUsersSinceAsync(DateTime desde)
    {
        var rows = await _context.Usuarios
            .Where(u => u.CreadoEn >= desde)
            .GroupBy(u => new { u.CreadoEn.Year, u.CreadoEn.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Cantidad = g.Count() })
            .ToListAsync();

        return rows.Select(r => (r.Year, r.Month, r.Cantidad)).ToList();
    }

    public async Task<IReadOnlyList<(EstadoMembresia Estado, int Count)>> GetMembershipsGroupedByStatusAsync()
    {
        var rows = await _context.Membresias
            .GroupBy(m => m.Estado)
            .Select(g => new { Estado = g.Key, Cantidad = g.Count() })
            .ToListAsync();

        return rows.Select(r => (r.Estado, r.Cantidad)).ToList();
    }
}
