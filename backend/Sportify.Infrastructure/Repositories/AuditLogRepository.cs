using Microsoft.EntityFrameworkCore;
using Sportify.Application.DTOs.Audit;
using Sportify.Application.Interfaces;
using Sportify.Domain.Entities;
using Sportify.Infrastructure.Persistence;

namespace Sportify.Infrastructure.Repositories;

public class AuditLogRepository : IAuditLogRepository
{
    private readonly SportifyDbContext _context;

    public AuditLogRepository(SportifyDbContext context)
    {
        _context = context;
    }

    public async Task AddAsync(AuditLog log)
    {
        _context.AuditLogs.Add(log);
        await _context.SaveChangesAsync();
    }

    public async Task<(IReadOnlyList<AuditLog> Items, int Total)> GetPagedAsync(AuditLogFilterDto filter)
    {
        var query = _context.AuditLogs.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.Rol))
        {
            var rol = filter.Rol.Trim().ToUpperInvariant();
            query = query.Where(a => a.Rol == rol);
        }

        if (filter.UsuarioId.HasValue)
        {
            query = query.Where(a => a.UsuarioId == filter.UsuarioId.Value);
        }

        if (!string.IsNullOrWhiteSpace(filter.Accion))
        {
            var accion = filter.Accion.Trim().ToUpperInvariant();
            query = query.Where(a => a.Accion == accion);
        }

        if (!string.IsNullOrWhiteSpace(filter.Entidad))
        {
            var entidad = filter.Entidad.Trim();
            query = query.Where(a => a.Entidad.Contains(entidad));
        }

        if (filter.Desde.HasValue)
        {
            query = query.Where(a => a.FechaHoraColombia >= filter.Desde.Value);
        }

        if (filter.Hasta.HasValue)
        {
            query = query.Where(a => a.FechaHoraColombia <= filter.Hasta.Value);
        }

        var total = await query.CountAsync();

        var items = await query
            .OrderByDescending(a => a.FechaHoraColombia)
            .ThenByDescending(a => a.Id)
            .Skip(filter.Skip)
            .Take(filter.PageSize)
            .ToListAsync();

        return (items, total);
    }
}
