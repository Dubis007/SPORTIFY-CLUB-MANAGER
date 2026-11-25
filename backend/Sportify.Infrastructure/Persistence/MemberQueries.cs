using Microsoft.EntityFrameworkCore;

namespace Sportify.Infrastructure.Persistence;

internal static class MemberQueries
{
    /// <summary>Deportista con la cuenta activa: a quien se registra asistencia, se convoca o se le asigna membresía.</summary>
    public static Task<bool> IsActiveMemberAsync(this SportifyDbContext context, int usuarioId) =>
        context.Usuarios.AnyAsync(u =>
            u.Id == usuarioId && u.Activo && u.UsuarioRoles.Any(ur => ur.Rol.Nombre == "MIEMBRO"));
}
