using Microsoft.EntityFrameworkCore;
using Sportify.Application.DTOs.Locations;
using Sportify.Application.Interfaces;
using Sportify.Domain.Entities;
using Sportify.Domain.Rules;
using Sportify.Domain.Time;
using Sportify.Infrastructure.Persistence;

namespace Sportify.Infrastructure.Repositories;

public class LocationRepository : ILocationRepository
{
    private readonly SportifyDbContext _context;

    public LocationRepository(SportifyDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<LocationDto>> GetAllWithStatsAsync()
    {
        var sedes = await _context.Sedes
            .Select(s => new LocationDto
            {
                Id = s.Id,
                ClubId = s.ClubId,
                CodigoOficial = s.CodigoOficial,
                Nombre = s.Nombre,
                Direccion = s.Direccion,
                Ciudad = s.Ciudad,
                Telefono = s.Telefono,
                Activo = s.Activo,
                CreadoEn = s.CreadoEn,
                UsuariosActivos = _context.Usuarios.Count(u => u.SedeId == s.Id && u.Activo && u.UsuarioRoles.Any(ur => ur.Rol.Nombre == "MIEMBRO")),
                Empleados = _context.Usuarios.Count(u => u.SedeId == s.Id && u.Activo && u.UsuarioRoles.Any(ur => ur.Rol.Nombre != "MIEMBRO" && ur.Rol.Nombre != "SUPERADMIN"))
            })
            .ToListAsync();

        var sedeIds = sedes.Select(s => s.Id).ToList();
        if (sedeIds.Count == 0)
            return sedes;

        // Sin los filtros globales de borrado/titularidad, pero acotado a las sedes visibles del club actual
        var usuarios = await _context.Usuarios.IgnoreQueryFilters()
            .Where(u => u.SedeId != null && sedeIds.Contains(u.SedeId.Value))
            .GroupBy(u => u.SedeId)
            .Select(g => new { SedeId = g.Key, Total = g.Count() })
            .ToDictionaryAsync(x => x.SedeId!.Value, x => x.Total);
        var deportistas = await _context.Usuarios.IgnoreQueryFilters()
            .Where(u => u.SedeId != null && sedeIds.Contains(u.SedeId.Value) && u.UsuarioRoles.Any(ur => ur.Rol.Nombre == "MIEMBRO"))
            .GroupBy(u => u.SedeId)
            .Select(g => new { SedeId = g.Key, Total = g.Count() })
            .ToDictionaryAsync(x => x.SedeId!.Value, x => x.Total);
        var entrenamientos = await _context.Entrenamientos.IgnoreQueryFilters()
            .Where(e => sedeIds.Contains(e.SedeId))
            .GroupBy(e => e.SedeId)
            .Select(g => new { SedeId = g.Key, Total = g.Count() })
            .ToDictionaryAsync(x => x.SedeId, x => x.Total);

        foreach (var sede in sedes)
        {
            sede.UsuariosVinculados = usuarios.GetValueOrDefault(sede.Id);
            sede.DeportistasVinculados = deportistas.GetValueOrDefault(sede.Id);
            sede.EntrenamientosVinculados = entrenamientos.GetValueOrDefault(sede.Id);
        }

        return sedes;
    }

    public async Task<Sede?> GetByIdAsync(int id)
    {
        return await _context.Sedes.FirstOrDefaultAsync(s => s.Id == id);
    }

    public async Task<Sede?> GetOfficialSedeByCodeAsync(int clubId, string codigoOficial)
    {
        var code = (codigoOficial ?? string.Empty).Trim().ToUpperInvariant();
        return await _context.Sedes
            .FirstOrDefaultAsync(s => s.ClubId == clubId && s.CodigoOficial == code);
    }

    public async Task<Sede> AddAsync(Sede sede)
    {
        _context.Sedes.Add(sede);
        await _context.SaveChangesAsync();
        return sede;
    }

    public async Task UpdateAsync(Sede sede)
    {
        _context.Sedes.Update(sede);
        await _context.SaveChangesAsync();
    }

    public async Task<int> DeactivateAndTransferAthletesAsync(Sede origen, Sede destino)
    {
        await using var tx = await _context.Database.BeginTransactionAsync();

        var destinoActual = await _context.Sedes.FirstOrDefaultAsync(s => s.Id == destino.Id);
        if (destinoActual is null || !destinoActual.Activo)
        {
            await tx.RollbackAsync();
            throw new InvalidOperationException(
                $"No se puede desactivar '{origen.Nombre}' porque la otra modalidad oficial está inactiva. " +
                "Siempre debe permanecer activa al menos una sede oficial (ESCUELA o CLUB).");
        }

        var deportistas = await _context.Usuarios
            .IgnoreQueryFilters()
            .Where(u => u.SedeId == origen.Id && u.ClubId == origen.ClubId && u.UsuarioRoles.Any(ur => ur.Rol.Nombre == "MIEMBRO"))
            .ToListAsync();

        var now = ColombiaClock.Now;
        foreach (var deportista in deportistas)
        {
            SportifyCategoryRules.TransferAthleteToSede(deportista, destinoActual, now);
        }

        origen.Activo = false;
        _context.Sedes.Update(origen);
        await _context.SaveChangesAsync();
        await tx.CommitAsync();

        return deportistas.Count;
    }

    public async Task<(int Usuarios, int Entrenamientos)> CountUsageAsync(int id)
    {
        var usuarios = await _context.Usuarios.IgnoreQueryFilters().CountAsync(u => u.SedeId == id);
        var entrenamientos = await _context.Entrenamientos.IgnoreQueryFilters().CountAsync(e => e.SedeId == id);
        return (usuarios, entrenamientos);
    }

    public async Task DeleteAsync(Sede sede)
    {
        _context.Sedes.Remove(sede);
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (MySqlErrors.NumberOf(ex) == MySqlErrors.RowIsReferenced)
        {
            // Alguien la vinculó entre el conteo y el borrado: se deja de rastrear para que el registro de auditoría no reintente el borrado
            _context.Entry(sede).State = EntityState.Unchanged;
            throw new InvalidOperationException(
                $"No se puede eliminar la sede '{sede.Nombre}' porque ya tiene registros vinculados. Desactívela para conservar el historial.");
        }
    }
}
