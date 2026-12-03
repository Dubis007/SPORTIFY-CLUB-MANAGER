using Microsoft.EntityFrameworkCore;
using Sportify.Application.Interfaces;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Infrastructure.Persistence;

namespace Sportify.Infrastructure.Repositories;

public class MembershipRepository : IMembershipRepository
{
    private readonly SportifyDbContext _context;

    public MembershipRepository(SportifyDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<PlanMembresia>> GetActivePlansAsync()
    {
        return await _context.PlanesMembresia
            .Where(p => p.Activo)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<Membresia>> GetAllWithDetailsAsync()
    {
        return await _context.Membresias
            .Include(m => m.Usuario)
            .Include(m => m.PlanMembresia)
            .OrderByDescending(m => m.FechaInicio)
            .ToListAsync();
    }

    public async Task<IReadOnlyList<Membresia>> GetByUserIdWithDetailsAsync(int userId)
    {
        return await _context.Membresias
            .Include(m => m.Usuario)
            .Include(m => m.PlanMembresia)
            .Where(m => m.UsuarioId == userId)
            .OrderByDescending(m => m.FechaInicio)
            .ToListAsync();
    }

    public async Task<Membresia?> GetByIdWithDetailsAsync(int id)
    {
        return await _context.Membresias
            .Include(m => m.Usuario)
            .Include(m => m.PlanMembresia)
            .FirstOrDefaultAsync(m => m.Id == id);
    }

    public Task<bool> IsActiveMemberAsync(int userId) => _context.IsActiveMemberAsync(userId);

    public async Task<bool> HasActiveOrPendingMembershipAsync(int userId)
    {
        return await _context.Membresias.AnyAsync(m =>
            m.UsuarioId == userId &&
            (m.Estado == EstadoMembresia.ACTIVA || m.Estado == EstadoMembresia.PENDIENTE));
    }

    public async Task<PlanMembresia?> GetPlanByIdAsync(int planId)
    {
        return await _context.PlanesMembresia.FirstOrDefaultAsync(p => p.Id == planId);
    }

    public async Task<Membresia> AddAsync(Membresia membresia)
    {
        _context.Membresias.Add(membresia);
        await _context.SaveChangesAsync();

        await _context.Entry(membresia).Reference(m => m.Usuario).LoadAsync();
        await _context.Entry(membresia).Reference(m => m.PlanMembresia).LoadAsync();
        return membresia;
    }

    public async Task UpdateAsync(Membresia membresia)
    {
        _context.TrackForUpdate(membresia);
        await _context.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<Pago>> GetPaymentsForMembershipsAsync(IEnumerable<int> membershipIds)
    {
        var ids = membershipIds.Distinct().ToList();
        if (ids.Count == 0)
            return [];

        return await _context.Pagos
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(p => p.MembresiaId.HasValue && ids.Contains(p.MembresiaId.Value))
            .ToListAsync();
    }

    public async Task<IReadOnlyList<LiquidacionMensual>> GetLiquidacionesByUsersAsync(IEnumerable<int> usuarioIds)
    {
        var ids = usuarioIds.Distinct().ToList();
        if (ids.Count == 0)
            return [];

        return await _context.LiquidacionesMensuales
            .AsNoTracking()
            .Where(l => ids.Contains(l.UsuarioId))
            .ToListAsync();
    }

    public async Task<IReadOnlyList<MovimientoSaldoFavor>> GetCreditMovementsByUsersAsync(IEnumerable<int> usuarioIds)
    {
        var ids = usuarioIds.Distinct().ToList();
        if (ids.Count == 0)
            return [];

        return await _context.MovimientosSaldoFavor
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => ids.Contains(s.UsuarioId))
            .ToListAsync();
    }

    public async Task<IReadOnlyList<string>> HardDeleteAsync(Membresia membresia)
    {
        var pagosAsociados = await _context.Pagos
            .IgnoreQueryFilters()
            .Include(p => p.Comprobante)
            .Where(p => p.MembresiaId == membresia.Id)
            .ToListAsync();

        var rutasComprobantes = pagosAsociados
            .Select(p => p.Comprobante?.RutaArchivo)
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(r => r!)
            .ToList();

        if (pagosAsociados.Count > 0)
        {
            _context.Pagos.RemoveRange(pagosAsociados);
        }

        var liquidacionesAsociadas = await _context.LiquidacionesMensuales
            .Where(l => l.MembresiaId == membresia.Id)
            .ToListAsync();

        if (liquidacionesAsociadas.Count > 0)
        {
            _context.LiquidacionesMensuales.RemoveRange(liquidacionesAsociadas);
        }

        await RemoveCreditMovementsAsync(membresia, pagosAsociados.Select(p => p.Id).ToHashSet());

        _context.Membresias.Remove(membresia);
        await _context.SaveChangesAsync();
        return rutasComprobantes;
    }

    /// <summary>
    /// Borra los movimientos del saldo a favor de la membresía. Si el saldo que generó ya se usó en otra, quitarlo dejaría
    /// al deportista con saldo negativo y esa cuota pagada con dinero que ya no existe: el borrado se rechaza.
    /// </summary>
    private async Task RemoveCreditMovementsAsync(Membresia membresia, HashSet<int> pagosDeLaMembresia)
    {
        var movimientos = await _context.MovimientosSaldoFavor
            .IgnoreQueryFilters()
            .Where(s => s.UsuarioId == membresia.UsuarioId)
            .ToListAsync();

        var propios = movimientos
            .Where(s => s.MembresiaId == membresia.Id || (s.PagoId is int pagoId && pagosDeLaMembresia.Contains(pagoId)))
            .ToList();
        if (movimientos.Except(propios).Sum(s => s.MontoConSigno) < 0)
        {
            throw new InvalidOperationException(
                "No se puede eliminar la membresía: el saldo a favor que generó ya se aplicó a una cuota de otra.");
        }

        _context.MovimientosSaldoFavor.RemoveRange(propios);
    }
}
