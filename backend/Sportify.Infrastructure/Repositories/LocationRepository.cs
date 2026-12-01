using Microsoft.EntityFrameworkCore;
using Sportify.Application.DTOs.Locations;
using Sportify.Application.Interfaces;
using Sportify.Domain.Entities;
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
                Nombre = s.Nombre,
                Direccion = s.Direccion,
                Ciudad = s.Ciudad,
                Telefono = s.Telefono,
                Activo = s.Activo,
                CreadoEn = s.CreadoEn,
                UsuariosActivos = _context.Usuarios.Count(u => u.SedeId == s.Id && u.Activo && u.UsuarioRoles.Any(ur => ur.Rol.Nombre == "MIEMBRO")),
                Empleados = _context.Usuarios.Count(u => u.SedeId == s.Id && u.Activo && u.UsuarioRoles.Any(ur => ur.Rol.Nombre != "MIEMBRO"))
            })
            .ToListAsync();

        // Sin los filtros globales: la clave foránea también cuenta a los inactivos y a los entrenamientos borrados
        var usuarios = await _context.Usuarios.IgnoreQueryFilters()
            .Where(u => u.SedeId != null)
            .GroupBy(u => u.SedeId)
            .Select(g => new { SedeId = g.Key, Total = g.Count() })
            .ToDictionaryAsync(x => x.SedeId!.Value, x => x.Total);
        var entrenamientos = await _context.Entrenamientos.IgnoreQueryFilters()
            .GroupBy(e => e.SedeId)
            .Select(g => new { SedeId = g.Key, Total = g.Count() })
            .ToDictionaryAsync(x => x.SedeId, x => x.Total);

        foreach (var sede in sedes)
        {
            sede.UsuariosVinculados = usuarios.GetValueOrDefault(sede.Id);
            sede.EntrenamientosVinculados = entrenamientos.GetValueOrDefault(sede.Id);
        }

        return sedes;
    }

    public async Task<Sede?> GetByIdAsync(int id)
    {
        return await _context.Sedes.FindAsync(id);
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
