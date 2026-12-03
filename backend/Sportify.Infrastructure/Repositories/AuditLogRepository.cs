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
        var query = ApplyFilter(_context.AuditLogs.AsNoTracking(), filter);

        var total = await query.CountAsync();

        var items = await query
            .OrderByDescending(a => a.FechaHoraColombia)
            .ThenByDescending(a => a.Id)
            .Skip(filter.Skip)
            .Take(filter.PageSize)
            .ToListAsync();

        return (items, total);
    }

    public static IQueryable<AuditLog> ApplyFilter(IQueryable<AuditLog> query, AuditLogFilterDto filter)
    {
        if (filter.ClubId.HasValue)
        {
            query = query.Where(a => a.ClubId == filter.ClubId.Value);
        }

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
            query = query.Where(a => a.Accion.Contains(accion));
        }

        if (!string.IsNullOrWhiteSpace(filter.Entidad))
        {
            var entidad = filter.Entidad.Trim();
            query = query.Where(a => a.Entidad.Contains(entidad));
        }

        if (filter.Desde.HasValue)
        {
            var desde = filter.Desde.Value.ToDateTime(TimeOnly.MinValue);
            query = query.Where(a => a.FechaHoraColombia >= desde);
        }

        // El día final va completo: antes "hasta hoy" dejaba por fuera todo lo de hoy
        if (filter.Hasta.HasValue && filter.Hasta.Value < DateOnly.MaxValue)
        {
            var siguiente = filter.Hasta.Value.AddDays(1).ToDateTime(TimeOnly.MinValue);
            query = query.Where(a => a.FechaHoraColombia < siguiente);
        }

        return query;
    }
}
