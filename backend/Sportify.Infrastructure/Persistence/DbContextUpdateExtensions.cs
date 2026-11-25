using Microsoft.EntityFrameworkCore;

namespace Sportify.Infrastructure.Persistence;

public static class DbContextUpdateExtensions
{
    /// <summary>
    /// Deja lista una entidad para guardar solo las columnas que cambiaron. <c>DbSet.Update()</c> marca como modificado
    /// todo el grafo cargado (el titular con sus membresías y pagos, el plan, el aprobador) y reescribía con los valores
    /// leídos antes lo que otra petición acababa de guardar: editar un perfil podía deshacer un pago aprobado.
    /// </summary>
    public static void TrackForUpdate<TEntity>(this DbContext context, TEntity entity) where TEntity : class
    {
        // Las entidades leídas con seguimiento ya saben qué cambió; las demás se adjuntan completas
        if (context.Entry(entity).State == EntityState.Detached)
            context.Set<TEntity>().Update(entity);
    }
}
