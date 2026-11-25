using Microsoft.EntityFrameworkCore;
using Sportify.Application.DTOs.Payments;
using Sportify.Application.Interfaces;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Infrastructure.Persistence;

namespace Sportify.Infrastructure.Repositories;

public class PaymentRepository : IPaymentRepository
{
    private readonly SportifyDbContext _context;

    public PaymentRepository(SportifyDbContext context)
    {
        _context = context;
    }

    /// <summary>Pagos que cumplen los filtros del listado.</summary>
    public static IQueryable<Pago> ApplyFilter(IQueryable<Pago> query, PaymentFilterDto filter)
    {
        if (filter.Estado.HasValue)
            query = query.Where(p => p.Estado == filter.Estado.Value);

        if (!string.IsNullOrWhiteSpace(filter.Buscar))
        {
            var texto = filter.Buscar.Trim();
            // "12" o "#12" también es el número del pago
            var numero = int.TryParse(texto.TrimStart('#'), out var id) ? id : 0;
            query = query.Where(p =>
                p.Id == numero
                || (p.Usuario.Nombre + " " + p.Usuario.Apellido).Contains(texto)
                || p.Usuario.NumeroDocumento.Contains(texto));
        }

        if (filter.Desde.HasValue)
        {
            var desde = filter.Desde.Value.ToDateTime(TimeOnly.MinValue);
            query = query.Where(p => p.FechaPago >= desde);
        }

        // El día final va completo
        if (filter.Hasta.HasValue && filter.Hasta.Value < DateOnly.MaxValue)
        {
            var siguiente = filter.Hasta.Value.AddDays(1).ToDateTime(TimeOnly.MinValue);
            query = query.Where(p => p.FechaPago < siguiente);
        }

        return query;
    }

    public async Task<(IReadOnlyList<Pago> Items, int Total)> GetPagedAsync(PaymentFilterDto filter)
    {
        var query = ApplyFilter(_context.Pagos.AsNoTracking(), filter);

        var total = await query.CountAsync();

        var items = await query
            .Include(p => p.Usuario)
            .Include(p => p.Comprobante)
            .Include(p => p.AprobadoPor)
            .Include(p => p.Competencia)
            .Include(p => p.Membresia)
                .ThenInclude(m => m!.PlanMembresia)
            .OrderByDescending(p => p.FechaPago)
            .ThenByDescending(p => p.Id)
            .Skip(filter.Skip)
            .Take(filter.PageSize)
            .ToListAsync();

        return (items, total);
    }

    public async Task<PaymentSummaryDto> GetSummaryAsync()
    {
        var pendientes = await _context.Pagos.CountAsync(p => p.Estado == EstadoPago.PENDIENTE);
        var totalAprobado = await _context.Pagos
            .Where(p => p.Estado == EstadoPago.APROBADO)
            .SumAsync(p => p.MontoCOP);
        var totalPendiente = await _context.Pagos
            .Where(p => p.Estado == EstadoPago.PENDIENTE)
            .SumAsync(p => p.MontoCOP);

        return new PaymentSummaryDto
        {
            Pendientes = pendientes,
            TotalAprobadoCOP = totalAprobado,
            TotalPendienteCOP = totalPendiente
        };
    }

    public async Task<Pago?> GetByIdAsync(int id)
    {
        return await _context.Pagos
            .Include(p => p.Usuario)
            .Include(p => p.Comprobante)
            .Include(p => p.AprobadoPor)
            .Include(p => p.Competencia)
            .Include(p => p.Membresia)
                .ThenInclude(m => m!.PlanMembresia)
            .FirstOrDefaultAsync(p => p.Id == id);
    }

    public async Task<Pago> CreateAsync(Pago pago)
    {
        _context.Pagos.Add(pago);
        await _context.SaveChangesAsync();
        return pago;
    }

    public async Task UpdateAsync(Pago pago)
    {
        _context.TrackForUpdate(pago);
        await _context.SaveChangesAsync();
    }

    public async Task<Membresia?> GetMembresiaByIdAsync(int membresiaId)
    {
        return await _context.Membresias
            .Include(m => m.PlanMembresia)
            .FirstOrDefaultAsync(m => m.Id == membresiaId);
    }

    public async Task<Competencia?> GetCompetenciaByIdAsync(int competenciaId)
    {
        return await _context.Competencias
            .FirstOrDefaultAsync(c => c.Id == competenciaId && c.EliminadoEn == null);
    }

    public async Task<List<Pago>> GetApprovedPaymentsByUserAsync(int usuarioId)
    {
        return await _context.Pagos
            .AsNoTracking()
            .Where(p => p.UsuarioId == usuarioId && p.Estado == EstadoPago.APROBADO)
            .ToListAsync();
    }

    public async Task<List<Pago>> GetPaymentsByMembershipAsync(int membresiaId)
    {
        return await _context.Pagos
            .AsNoTracking()
            .Where(p => p.MembresiaId == membresiaId)
            .ToListAsync();
    }

    public async Task<List<LiquidacionMensual>> GetLiquidacionesByUserAsync(int usuarioId)
    {
        return await _context.LiquidacionesMensuales
            .AsNoTracking()
            .Where(l => l.UsuarioId == usuarioId)
            .ToListAsync();
    }

    public async Task<List<Membresia>> GetMembershipsByUserAsync(int usuarioId)
    {
        return await _context.Membresias
            .AsNoTracking()
            .Where(m => m.UsuarioId == usuarioId)
            .ToListAsync();
    }

    public async Task<bool> UserExistsAsync(int usuarioId)
    {
        return await _context.Usuarios.AnyAsync(u => u.Id == usuarioId);
    }

    public async Task<Usuario?> GetUserWithFinancialHistoryAsync(int usuarioId)
    {
        return await _context.Usuarios
            .Include(u => u.Sede)
            .Include(u => u.Membresias)
                .ThenInclude(m => m.PlanMembresia)
            .Include(u => u.Pagos)
            .FirstOrDefaultAsync(u => u.Id == usuarioId);
    }

    public async Task<List<Usuario>> GetAllMembersWithFinancialHistoryAsync()
    {
        return await _context.Usuarios
            .AsNoTracking()
            .Include(u => u.Sede)
            .Include(u => u.UsuarioRoles)
                .ThenInclude(ur => ur.Rol)
            .Include(u => u.Membresias)
                .ThenInclude(m => m.PlanMembresia)
            .Include(u => u.Pagos)
            .Where(u => u.Activo && u.UsuarioRoles.Any(ur => ur.Rol != null && ur.Rol.Nombre == "MIEMBRO"))
            .ToListAsync();
    }

    public async Task UpdateUserAsync(Usuario usuario)
    {
        _context.TrackForUpdate(usuario);
        await _context.SaveChangesAsync();
    }

    public async Task<IEnumerable<Usuario>> GetMembersForOptionsAsync()
    {
        return await _context.Usuarios
            .Include(u => u.UsuarioRoles)
            .ThenInclude(ur => ur.Rol)
            .Where(u => u.Activo && u.UsuarioRoles.Any(ur => ur.Rol != null && ur.Rol.Nombre == "MIEMBRO"))
            .OrderBy(u => u.Nombre)
            .ToListAsync();
    }

    public async Task<IEnumerable<Membresia>> GetMembershipsForOptionsAsync()
    {
        return await _context.Membresias
            .Include(m => m.PlanMembresia)
            .ToListAsync();
    }

    public async Task CreateComprobanteAsync(ComprobantePago comprobante)
    {
        _context.ComprobantesPago.Add(comprobante);
        await _context.SaveChangesAsync();
    }

    public async Task UpdateMembresiaAsync(Membresia membresia)
    {
        _context.TrackForUpdate(membresia);
        await _context.SaveChangesAsync();
    }

    public async Task<Dictionary<int, decimal>> GetCreditBalancesAsync(int? usuarioId = null)
    {
        var totales = await _context.MovimientosSaldoFavor
            .AsNoTracking()
            .Where(s => usuarioId == null || s.UsuarioId == usuarioId)
            .GroupBy(s => new { s.UsuarioId, s.Tipo })
            .Select(g => new { g.Key.UsuarioId, g.Key.Tipo, Total = g.Sum(s => s.MontoCOP) })
            .ToListAsync();

        return totales
            .GroupBy(t => t.UsuarioId)
            .ToDictionary(g => g.Key, g => g.Sum(t => t.Tipo == TipoMovimientoSaldo.GENERADO ? t.Total : -t.Total));
    }

    public async Task<List<MovimientoSaldoFavor>> GetCreditMovementsAsync(int usuarioId)
    {
        return await _context.MovimientosSaldoFavor
            .AsNoTracking()
            .Where(s => s.UsuarioId == usuarioId)
            .OrderByDescending(s => s.Fecha)
            .ThenByDescending(s => s.Id)
            .ToListAsync();
    }

    public async Task AddCreditMovementAsync(MovimientoSaldoFavor movimiento)
    {
        _context.MovimientosSaldoFavor.Add(movimiento);
        await _context.SaveChangesAsync();
    }
}
