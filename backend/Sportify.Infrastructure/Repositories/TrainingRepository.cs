using Microsoft.EntityFrameworkCore;
using Sportify.Application.Interfaces;
using Sportify.Domain.Entities;
using Sportify.Infrastructure.Persistence;

namespace Sportify.Infrastructure.Repositories;

public class TrainingRepository : ITrainingRepository
{
    private readonly SportifyDbContext _context;

    public TrainingRepository(SportifyDbContext context)
    {
        _context = context;
    }

    public async Task<List<Entrenamiento>> GetAllActiveAsync()
    {
        return await _context.Entrenamientos
            .Include(e => e.Asistencias)
            .Include(e => e.Sede)
            .Include(e => e.Entrenador)
            .Where(e => e.EliminadoEn == null)
            .ToListAsync();
    }

    public async Task<Entrenamiento?> GetByIdActiveAsync(int id)
    {
        return await _context.Entrenamientos
            .Include(e => e.Sede)
            .Include(e => e.Entrenador)
            .FirstOrDefaultAsync(e => e.Id == id && e.EliminadoEn == null);
    }

    public async Task<List<Sede>> GetActiveSedesAsync()
    {
        return await _context.Sedes
            .AsNoTracking()
            .Where(s => s.Activo)
            .ToListAsync();
    }

    public async Task<Sede?> GetSedeByIdAsync(int sedeId)
    {
        return await _context.Sedes
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == sedeId);
    }

    public async Task<List<Usuario>> GetActiveCoachesAsync()
    {
        return await _context.Usuarios
            .AsNoTracking()
            .Where(u => u.Activo && u.UsuarioRoles.Any(ur => ur.Rol.Nombre == "ENTRENADOR"))
            .ToListAsync();
    }

    public async Task<Usuario?> GetActiveCoachByIdAsync(int usuarioId)
    {
        return await _context.Usuarios
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == usuarioId
                && u.Activo
                && u.UsuarioRoles.Any(ur => ur.Rol.Nombre == "ENTRENADOR"));
    }

    public async Task<Usuario?> GetUserByIdAsync(int usuarioId)
    {
        return await _context.Usuarios
            .AsNoTracking()
            .Include(u => u.Sede)
            .FirstOrDefaultAsync(u => u.Id == usuarioId);
    }

    public async Task<Entrenamiento?> GetByIdAsync(int id)
    {
        return await _context.Entrenamientos.FindAsync(id);
    }

    public async Task AddAsync(Entrenamiento entrenamiento)
    {
        _context.Entrenamientos.Add(entrenamiento);
        await _context.SaveChangesAsync();
    }

    public async Task UpdateAsync(Entrenamiento entrenamiento)
    {
        _context.Entrenamientos.Update(entrenamiento);
        await _context.SaveChangesAsync();
    }

    public async Task<List<Asistencia>> GetAsistenciasByEntrenamientoIdAsync(int entrenamientoId)
    {
        return await _context.Asistencias
            .Where(a => a.EntrenamientoId == entrenamientoId)
            .ToListAsync();
    }

    public async Task<List<Asistencia>> GetAsistenciasByMonthAsync(int year, int month)
    {
        return await _context.Asistencias
            .AsNoTracking()
            .Include(a => a.Entrenamiento)
            .Include(a => a.Usuario)
                .ThenInclude(u => u.Sede)
            .Where(a => a.Entrenamiento != null
                && a.Entrenamiento.EliminadoEn == null
                && a.Entrenamiento.FechaHora.Year == year
                && a.Entrenamiento.FechaHora.Month == month)
            .ToListAsync();
    }

    public async Task<List<Usuario>> GetActiveMembersAsync()
    {
        return await _context.Usuarios
            .Include(u => u.Sede)
            .Include(u => u.UsuarioRoles)
                .ThenInclude(ur => ur.Rol)
            .Where(u => u.Activo && u.UsuarioRoles.Any(ur => ur.Rol.Nombre == "MIEMBRO"))
            .ToListAsync();
    }

    public async Task<bool> IsActiveMemberAsync(int usuarioId)
    {
        return await _context.Usuarios
            .AnyAsync(u => u.Id == usuarioId && u.Activo && u.UsuarioRoles.Any(ur => ur.Rol.Nombre == "MIEMBRO"));
    }

    public async Task<Asistencia?> GetAsistenciaAsync(int entrenamientoId, int usuarioId)
    {
        return await _context.Asistencias
            .FirstOrDefaultAsync(a => a.EntrenamientoId == entrenamientoId && a.UsuarioId == usuarioId);
    }

    public async Task AddAsistenciaAsync(Asistencia asistencia)
    {
        _context.Asistencias.Add(asistencia);
        await _context.SaveChangesAsync();
    }

    public async Task SaveChangesAsync()
    {
        await _context.SaveChangesAsync();
    }
}
