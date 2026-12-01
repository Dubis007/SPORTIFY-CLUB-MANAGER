using MySql.Data.MySqlClient;

namespace Sportify.Infrastructure.Persistence;

public static class MySqlErrors
{
    public const int DuplicateKey = 1062;
    public const int LockWaitTimeout = 1205;
    /// <summary>Otra tabla apunta al registro que se intenta borrar (clave foránea sin cascada).</summary>
    public const int RowIsReferenced = 1451;
    public const int Deadlock = 1213;

    /// <summary>Código del error de la base, aunque venga envuelto en una excepción de EF.</summary>
    public static int? NumberOf(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is MySqlException mySqlException)
                return mySqlException.Number;
        }

        return null;
    }
}
