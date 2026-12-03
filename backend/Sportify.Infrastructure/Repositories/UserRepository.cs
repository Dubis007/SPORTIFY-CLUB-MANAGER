using Microsoft.EntityFrameworkCore;
using Sportify.Application.Interfaces;
using Sportify.Domain.Entities;
using Sportify.Infrastructure.Persistence;

namespace Sportify.Infrastructure.Repositories;

public class UserRepository : IUserRepository
{
    private readonly SportifyDbContext _context;

    public UserRepository(SportifyDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<Usuario>> GetAllAsync()
    {
        return await _context.Usuarios
            .Include(u => u.Sede)
            .Include(u => u.UsuarioRoles)
                .ThenInclude(ur => ur.Rol)
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task<Usuario?> GetByIdAsync(int id)
    {
        return await _context.Usuarios
            .Include(u => u.Club)
            .Include(u => u.Sede)
            .Include(u => u.UsuarioRoles)
                .ThenInclude(ur => ur.Rol)
            .Include(u => u.Membresias)
                .ThenInclude(m => m.PlanMembresia)
            .Include(u => u.Pagos)
            .FirstOrDefaultAsync(u => u.Id == id);
    }

    public async Task<Usuario?> GetByEmailAsync(string email)
    {
        var normalizedEmail = (email ?? string.Empty).Trim();
        return await _context.Usuarios
            .IgnoreQueryFilters()
            .Include(u => u.Club)
            .Include(u => u.Sede)
            .Include(u => u.UsuarioRoles)
                .ThenInclude(ur => ur.Rol)
            .FirstOrDefaultAsync(u => u.Correo == normalizedEmail);
    }

    public async Task<Usuario?> GetByCarnetQrTokenAsync(string qrToken)
    {
        if (string.IsNullOrWhiteSpace(qrToken))
            return null;

        var cleanToken = qrToken.Trim();
        return await _context.Usuarios
            .IgnoreQueryFilters()
            .Include(u => u.Club)
            .Include(u => u.Sede)
            .Include(u => u.UsuarioRoles)
                .ThenInclude(ur => ur.Rol)
            .Include(u => u.Membresias)
                .ThenInclude(m => m.PlanMembresia)
            .FirstOrDefaultAsync(u => u.CarnetQrToken == cleanToken);
    }

    public async Task<string?> ReplaceCarnetQrAsync(int userId, string huella, string newToken)
    {
        // En una sola instrucción: si el carnet se abre en dos pestañas a la vez, las dos quedan con el mismo código
        await _context.Usuarios
            .Where(u => u.Id == userId && (u.CarnetQrToken == null || u.CarnetQrHuella != huella))
            .ExecuteUpdateAsync(s => s
                .SetProperty(u => u.CarnetQrToken, newToken)
                .SetProperty(u => u.CarnetQrHuella, huella));

        return await _context.Usuarios.Where(u => u.Id == userId).Select(u => u.CarnetQrToken).SingleOrDefaultAsync();
    }

    public async Task<Sede?> GetSedeByIdAsync(int sedeId)
    {
        return await _context.Sedes.FirstOrDefaultAsync(s => s.Id == sedeId);
    }

    public async Task<Sede?> GetOfficialSedeByCodeAsync(string codigoOficial)
    {
        var code = (codigoOficial ?? string.Empty).Trim().ToUpperInvariant();
        return await _context.Sedes.FirstOrDefaultAsync(s => s.CodigoOficial == code);
    }

    public async Task<Usuario> CreateAsync(Usuario usuario, string rolNombre = "MIEMBRO")
    {
        var role = await _context.Roles.FirstOrDefaultAsync(r => r.Nombre == rolNombre);
        if (role != null)
        {
            usuario.UsuarioRoles = new List<UsuarioRol>
            {
                new UsuarioRol { RolId = role.Id, AsignadoEn = DateTime.UtcNow }
            };
        }
        _context.Usuarios.Add(usuario);
        await _context.SaveChangesAsync();
        return usuario;
    }

    public async Task UpdateAsync(Usuario usuario)
    {
        _context.TrackForUpdate(usuario);
        await _context.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<string>> DeleteAsync(int id)
    {
        var usuario = await _context.Usuarios.FirstOrDefaultAsync(u => u.Id == id);
        if (usuario is null)
            return [];

        var rutas = new List<string>();
        if (!string.IsNullOrWhiteSpace(usuario.FotoCarnetRuta))
            rutas.Add(usuario.FotoCarnetRuta);

        // También los comprobantes de pagos con borrado lógico: la cascada los elimina de la base igual
        rutas.AddRange(await _context.ComprobantesPago
            .IgnoreQueryFilters()
            .Where(c => c.Pago.UsuarioId == id)
            .Select(c => c.RutaArchivo)
            .ToListAsync());

        // En una base existente Program.cs crea FichasMedicas, Acudientes, LiquidacionesMensuales y MovimientosSaldoFavor con
        // SQL directo y sin claves foráneas: la cascada de la base no las alcanza y quedaban registros sin dueño
        var fichas = await _context.FichasMedicas
            .Include(f => f.Acudientes)
            .Where(f => f.UsuarioId == id)
            .ToListAsync();
        _context.Acudientes.RemoveRange(fichas.SelectMany(f => f.Acudientes));
        _context.FichasMedicas.RemoveRange(fichas);
        _context.LiquidacionesMensuales.RemoveRange(
            await _context.LiquidacionesMensuales.Where(l => l.UsuarioId == id).ToListAsync());
        _context.MovimientosSaldoFavor.RemoveRange(
            await _context.MovimientosSaldoFavor.IgnoreQueryFilters().Where(s => s.UsuarioId == id).ToListAsync());

        _context.Usuarios.Remove(usuario);
        await _context.SaveChangesAsync();
        return rutas;
    }

    public async Task<(int PagosAprobados, int Entrenamientos, int Evaluaciones)> CountStaffHistoryAsync(int id)
    {
        // Con borrado lógico el registro sigue en la tabla y la clave foránea (NO ACTION) bloquea el borrado igual
        var pagosAprobados = await _context.Pagos.IgnoreQueryFilters().CountAsync(p => p.AprobadoPorId == id);
        var entrenamientos = await _context.Entrenamientos.IgnoreQueryFilters().CountAsync(e => e.EntrenadorId == id);
        var evaluaciones = await _context.EvaluacionesCompetencia.IgnoreQueryFilters().CountAsync(e => e.EvaluadoPorId == id);
        return (pagosAprobados, entrenamientos, evaluaciones);
    }

    public async Task UpdateRoleAsync(int userId, string rolNombre)
    {
        var rol = await _context.Roles.FirstOrDefaultAsync(r => r.Nombre == rolNombre);
        if (rol != null)
        {
            var userRoles = _context.UsuarioRoles.Where(ur => ur.UsuarioId == userId);
            _context.UsuarioRoles.RemoveRange(userRoles);
            
            _context.UsuarioRoles.Add(new UsuarioRol 
            { 
                UsuarioId = userId, 
                RolId = rol.Id, 
                AsignadoEn = DateTime.UtcNow 
            });
            await _context.SaveChangesAsync();
        }
    }

    public async Task<bool> HasOtherActiveAdminAsync(int userId) =>
        await _context.Usuarios.AnyAsync(u =>
            u.Id != userId && u.Activo && u.UsuarioRoles.Any(ur => ur.Rol.Nombre == "ADMIN"));

    public async Task<bool> DocumentExistsAsync(string numeroDocumento, int? excludeId = null)
    {
        var query = _context.Usuarios.Where(u => u.NumeroDocumento == numeroDocumento);
        if (excludeId.HasValue)
            query = query.Where(u => u.Id != excludeId.Value);

        return await query.AnyAsync();
    }

    public async Task<bool> EmailExistsAsync(string email, int? excludeId = null)
    {
        var query = _context.Usuarios.IgnoreQueryFilters().Where(u => u.Correo == email);
        if (excludeId.HasValue)
            query = query.Where(u => u.Id != excludeId.Value);
        return await query.AnyAsync();
    }

    public async Task<List<PasswordResetToken>> GetActiveTokensAsync(int userId)
    {
        return await _context.PasswordResetTokens
            .Where(t => t.UsuarioId == userId
                     && !t.Usado
                     && t.Expiracion > DateTime.UtcNow)
            .ToListAsync();
    }

    public async Task AddResetTokenAsync(PasswordResetToken token)
    {
        _context.PasswordResetTokens.Add(token);
        await _context.SaveChangesAsync();
    }

    public async Task UpdateResetTokenAsync(PasswordResetToken token)
    {
        _context.PasswordResetTokens.Update(token);
        await _context.SaveChangesAsync();
    }
}
