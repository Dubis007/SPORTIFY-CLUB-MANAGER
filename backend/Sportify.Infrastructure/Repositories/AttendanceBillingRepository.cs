using Microsoft.EntityFrameworkCore;
using Sportify.Application.Interfaces;
using Sportify.Domain.Entities;
using Sportify.Domain.Time;
using Sportify.Infrastructure.Persistence;

namespace Sportify.Infrastructure.Repositories;

public class AttendanceBillingRepository : IAttendanceBillingRepository
{
    private readonly SportifyDbContext _context;

    public AttendanceBillingRepository(SportifyDbContext context)
    {
        _context = context;
    }

    public async Task<List<Usuario>> GetActiveMembersWithMembershipsAsync()
    {
        return await _context.Usuarios
            .AsNoTracking()
            .Include(u => u.Sede)
            .Include(u => u.UsuarioRoles)
                .ThenInclude(ur => ur.Rol)
            .Include(u => u.Membresias)
                .ThenInclude(m => m.PlanMembresia)
            .Where(u => u.Activo && u.UsuarioRoles.Any(ur => ur.Rol.Nombre == "MIEMBRO"))
            .ToListAsync();
    }

    public async Task<List<Asistencia>> GetAttendancesByMonthAsync(int year, int month)
    {
        return await _context.Asistencias
            .AsNoTracking()
            .Include(a => a.Entrenamiento)
            .Where(a => a.Entrenamiento != null
                && a.Entrenamiento.EliminadoEn == null
                && a.Entrenamiento.FechaHora.Year == year
                && a.Entrenamiento.FechaHora.Month == month)
            .ToListAsync();
    }

    public async Task<List<LiquidacionMensual>> GetLiquidacionesByMonthAsync(int year, int month)
    {
        return await _context.LiquidacionesMensuales
            .AsNoTracking()
            .Where(l => l.Anio == year && l.Mes == month)
            .ToListAsync();
    }

    public async Task<LiquidacionMensual?> GetLiquidacionAsync(int usuarioId, int year, int month)
    {
        return await _context.LiquidacionesMensuales
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.UsuarioId == usuarioId && l.Anio == year && l.Mes == month);
    }

    public async Task<LiquidacionMensual> UpsertLiquidacionAsync(LiquidacionMensual liquidacion)
    {
        var existing = await _context.LiquidacionesMensuales
            .FirstOrDefaultAsync(l => l.UsuarioId == liquidacion.UsuarioId
                && l.Anio == liquidacion.Anio
                && l.Mes == liquidacion.Mes);

        if (existing is null)
        {
            liquidacion.FechaLiquidacion = ColombiaClock.Now;
            _context.LiquidacionesMensuales.Add(liquidacion);
            await _context.SaveChangesAsync();
            return liquidacion;
        }

        existing.MembresiaId = liquidacion.MembresiaId;
        existing.DiasAsistidos = liquidacion.DiasAsistidos;
        existing.PrecioBasePlanCOP = liquidacion.PrecioBasePlanCOP;
        existing.TipoLiquidacion = liquidacion.TipoLiquidacion;
        existing.MontoLiquidadoCOP = liquidacion.MontoLiquidadoCOP;
        existing.Observacion = liquidacion.Observacion;
        existing.LiquidadoPorId = liquidacion.LiquidadoPorId;
        existing.FechaLiquidacion = ColombiaClock.Now;

        await _context.SaveChangesAsync();
        return existing;
    }
}
