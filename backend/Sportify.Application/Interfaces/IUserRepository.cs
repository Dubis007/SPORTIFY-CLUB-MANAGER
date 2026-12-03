using Sportify.Domain.Entities;

namespace Sportify.Application.Interfaces;

public interface IUserRepository
{
    Task<IEnumerable<Usuario>> GetAllAsync();
    Task<Usuario?> GetByIdAsync(int id);
    Task<Usuario?> GetByEmailAsync(string email);
    Task<Usuario?> GetByCarnetQrTokenAsync(string qrToken);
    /// <summary>Guarda otro token del QR si el actual falta o es de otros datos. Devuelve el que queda vigente.</summary>
    Task<string?> ReplaceCarnetQrAsync(int userId, string huella, string newToken);
    /// <summary>Sede registrada con ese id (entidad del mismo contexto, para asignarla sin crear otra instancia).</summary>
    Task<Sede?> GetSedeByIdAsync(int sedeId);
    /// <summary>Sede oficial del club actual ("ESCUELA" o "CLUB").</summary>
    Task<Sede?> GetOfficialSedeByCodeAsync(string codigoOficial) => Task.FromResult<Sede?>(null);
    Task<Usuario> CreateAsync(Usuario usuario, string rolNombre = "MIEMBRO");
    Task UpdateAsync(Usuario usuario);
    /// <summary>
    /// Borra el usuario con su ficha médica, acudientes y liquidaciones. Devuelve las rutas de sus archivos
    /// (foto del carnet y comprobantes) para borrarlos del disco.
    /// </summary>
    Task<IReadOnlyList<string>> DeleteAsync(int id);
    /// <summary>Registros que quedan a nombre de un usuario del personal y que la base no deja borrar en cascada.</summary>
    Task<(int PagosAprobados, int Entrenamientos, int Evaluaciones)> CountStaffHistoryAsync(int id);
    Task UpdateRoleAsync(int userId, string rolNombre);
    /// <summary>Hay otra cuenta de administrador activa además de esa.</summary>
    Task<bool> HasOtherActiveAdminAsync(int userId);
    Task<bool> EmailExistsAsync(string email, int? excludeId = null);
    /// <summary>Otra cuenta ya tiene ese número de documento (el número es de una sola persona, sea CC o TI).</summary>
    Task<bool> DocumentExistsAsync(string numeroDocumento, int? excludeId = null);
    Task<List<PasswordResetToken>> GetActiveTokensAsync(int userId);
    Task AddResetTokenAsync(PasswordResetToken token);
    Task UpdateResetTokenAsync(PasswordResetToken token);
}
