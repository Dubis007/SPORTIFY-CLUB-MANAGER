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

    /// <summary>Por la fecha del entrenamiento: una planilla vieja que se llena hoy no es una asistencia de hoy.</summary>
    public static IQueryable<Usuario> ActiveMembersWithoutAttendanceSince(SportifyDbContext context, DateTime desde) =>
        context.Usuarios.Where(u =>
            u.Activo &&
            u.UsuarioRoles.Any(ur => ur.Rol.Nombre == "MIEMBRO") &&
            !u.Asistencias.Any(a => a.Presente && a.Entrenamiento.FechaHora >= desde));

    public async Task<IReadOnlyList<Membresia>> GetActiveMembersMembershipsAsync()
    {
        return await _context.Membresias
            .AsNoTracking()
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

    public Task<int> CountPaymentsByStatusAsync(EstadoPago estado)
    {
        return _context.Pagos.CountAsync(p => p.Estado == estado);
    }

    public Task<decimal> SumApprovedPaymentsSinceAsync(DateTime desde)
    {
        return _context.Pagos
            .Where(p => p.Estado == EstadoPago.APROBADO && p.FechaPago >= desde)
            .SumAsync(p => p.MontoCOP);
    }

    public Task<decimal> SumAllApprovedPaymentsAsync()
    {
        return _context.Pagos
            .Where(p => p.Estado == EstadoPago.APROBADO)
            .SumAsync(p => p.MontoCOP);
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

    public async Task<(int PresentCount, int TotalCount)> GetAttendanceTotalsAsync()
    {
        var total = await _context.Asistencias.CountAsync();
        if (total == 0)
        {
            return (0, 0);
        }

        var present = await _context.Asistencias.CountAsync(a => a.Presente);
        return (present, total);
    }

    public async Task<IReadOnlyList<(int Year, int Month, decimal TotalCOP)>> GetMonthlyApprovedPaymentsSinceAsync(DateTime desde)
    {
        var rows = await _context.Pagos
            .Where(p => p.Estado == EstadoPago.APROBADO && p.FechaPago >= desde)
            .GroupBy(p => new { p.FechaPago.Year, p.FechaPago.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Total = g.Sum(p => p.MontoCOP) })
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
