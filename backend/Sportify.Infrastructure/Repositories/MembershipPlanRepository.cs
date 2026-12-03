namespace Sportify.Infrastructure.Repositories;

using Microsoft.EntityFrameworkCore;
using Sportify.Application.Interfaces;
using Sportify.Domain.Entities;
using Sportify.Infrastructure.Persistence;
using System.Collections.Generic;
using System.Threading.Tasks;

public class MembershipPlanRepository : IMembershipPlanRepository
{
    private readonly SportifyDbContext _context;

    public MembershipPlanRepository(SportifyDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<PlanMembresia>> GetAllAsync()
    {
        return await _context.PlanesMembresia.ToListAsync();
    }

    public async Task<PlanMembresia?> GetByIdAsync(int id)
    {
        return await _context.PlanesMembresia.FirstOrDefaultAsync(p => p.Id == id);
    }

    public async Task<PlanMembresia> AddAsync(PlanMembresia plan)
    {
        _context.PlanesMembresia.Add(plan);
        await _context.SaveChangesAsync();
        return plan;
    }

    public async Task UpdateAsync(PlanMembresia plan)
    {
        _context.PlanesMembresia.Update(plan);
        await _context.SaveChangesAsync();
    }

    // Sin los filtros globales de titularidad/sede, pero acotado al club actual si RLS está activo
    public async Task<IReadOnlyDictionary<int, int>> CountMembershipsByPlanAsync()
    {
        var clubId = _context.IsRlsActive ? _context.CurrentClubId : null;
        var query = _context.Membresias.IgnoreQueryFilters().AsQueryable();
        if (clubId.HasValue)
            query = query.Where(m => m.ClubId == clubId.Value);

        return await query
            .GroupBy(m => m.PlanMembresiaId)
            .Select(g => new { PlanId = g.Key, Total = g.Count() })
            .ToDictionaryAsync(x => x.PlanId, x => x.Total);
    }

    public async Task<int> CountMembershipsAsync(int id)
    {
        return await _context.Membresias.IgnoreQueryFilters().CountAsync(m => m.PlanMembresiaId == id);
    }

    public async Task<bool> HasOtherActivePlanAsync(int id)
    {
        return await _context.PlanesMembresia.AnyAsync(p => p.Activo && p.Id != id);
    }

    public async Task DeleteAsync(PlanMembresia plan)
    {
        _context.PlanesMembresia.Remove(plan);
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (MySqlErrors.NumberOf(ex) == MySqlErrors.RowIsReferenced)
        {
            // Una membresía lo tomó entre el conteo y el borrado: se deja de rastrear para que el registro de auditoría no reintente el borrado
            _context.Entry(plan).State = EntityState.Unchanged;
            throw new InvalidOperationException(
                $"No se puede eliminar el plan '{plan.Nombre}' porque ya tiene membresías vinculadas. Desactívelo para conservar el historial.");
        }
    }

    public async Task SnapshotLegacyMembershipsAsync(int planId, decimal precioAnteriorCOP, int duracionAnteriorDias)
    {
        var heredadas = await _context.Membresias
            .IgnoreQueryFilters()
            .Where(m => m.PlanMembresiaId == planId && (m.PrecioPactadoCOP == null || m.DuracionDiasPactada == null))
            .ToListAsync();

        if (heredadas.Count == 0)
            return;

        foreach (var m in heredadas)
        {
            m.PrecioPactadoCOP ??= precioAnteriorCOP;
            m.DuracionDiasPactada ??= duracionAnteriorDias;
        }

        await _context.SaveChangesAsync();
    }
}
