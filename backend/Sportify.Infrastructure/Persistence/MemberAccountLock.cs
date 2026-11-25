using System.Data;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;
using Sportify.Application.Interfaces;

namespace Sportify.Infrastructure.Persistence;

/// <summary>
/// Bloqueo de la cuenta de un titular con una transacción y SELECT … FOR UPDATE.
/// <para>
/// Antes, dos aprobaciones simultáneas leían la misma membresía y la última en guardar borraba lo que sumó la otra; y
/// el mismo pago se podía aprobar dos veces, porque las dos peticiones lo veían PENDIENTE.
/// </para>
/// </summary>
public sealed class MemberAccountLock : IMemberAccountLock
{
    private const int MaxAttempts = 3;
    private const int MySqlLockWaitTimeout = 1205;
    private const int MySqlDeadlock = 1213;

    private readonly SportifyDbContext _context;

    public MemberAccountLock(SportifyDbContext context)
    {
        _context = context;
    }

    public Task<T> ForMemberAsync<T>(int usuarioId, Func<Task<T>> operation) =>
        RunAsync(() => Task.FromResult<int?>(usuarioId), operation);

    public Task<T> ForMembershipAsync<T>(int membresiaId, Func<Task<T>> operation) =>
        RunAsync(
            () => FirstIdAsync("SELECT UsuarioId AS Value FROM Membresias WHERE Id = {0}", membresiaId),
            operation);

    public Task<T> ForPaymentAsync<T>(int pagoId, Func<Task<T>> operation) =>
        RunAsync(
            () => FirstIdAsync(
                """
                SELECT COALESCE(m.UsuarioId, p.UsuarioId) AS Value
                FROM Pagos p LEFT JOIN Membresias m ON m.Id = p.MembresiaId
                WHERE p.Id = {0}
                """,
                pagoId),
            operation);

    private async Task<T> RunAsync<T>(Func<Task<int?>> resolveTitular, Func<Task<T>> operation)
    {
        // Una operación que ya corre dentro de otra se suma a su transacción
        if (_context.Database.CurrentTransaction is not null)
        {
            await LockAccountAsync(await resolveTitular());
            return await operation();
        }

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await RunInTransactionAsync(resolveTitular, operation);
            }
            catch (Exception ex) when (MySqlErrorNumber(ex) == MySqlDeadlock && attempt < MaxAttempts)
            {
                // La base deshizo esta transacción para liberar a la otra: se repite completa
            }
            catch (Exception ex) when (MySqlErrorNumber(ex) is MySqlDeadlock or MySqlLockWaitTimeout)
            {
                throw new InvalidOperationException(
                    "Otra operación sobre esta cuenta sigue en curso. Espera unos segundos e intenta de nuevo.", ex);
            }
        }
    }

    private async Task<T> RunInTransactionAsync<T>(Func<Task<int?>> resolveTitular, Func<Task<T>> operation)
    {
        // READ COMMITTED: cada lectura posterior al bloqueo ve lo último confirmado, y no una foto anterior a la espera
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        try
        {
            await LockAccountAsync(await resolveTitular());

            // Lo que se hubiera leído antes de obtener el bloqueo puede estar viejo
            _context.ChangeTracker.Clear();

            var result = await operation();
            await transaction.CommitAsync();
            return result;
        }
        catch
        {
            // La transacción se deshace: lo que la operación alcanzó a cambiar en memoria tampoco se debe guardar
            // después con otro SaveChanges de la misma petición (la auditoría, por ejemplo)
            _context.ChangeTracker.Clear();
            throw;
        }
    }

    /// <summary>Siempre en el mismo orden (titular y después sus membresías) para que dos operaciones no se bloqueen entre sí.</summary>
    private async Task LockAccountAsync(int? usuarioId)
    {
        if (usuarioId is not int titularId)
            return;

        await _context.Database
            .SqlQueryRaw<int>("SELECT Id AS Value FROM Usuarios WHERE Id = {0} FOR UPDATE", titularId)
            .ToListAsync();
        await _context.Database
            .SqlQueryRaw<int>("SELECT Id AS Value FROM Membresias WHERE UsuarioId = {0} ORDER BY Id FOR UPDATE", titularId)
            .ToListAsync();
    }

    private async Task<int?> FirstIdAsync(string sql, int id)
    {
        var ids = await _context.Database.SqlQueryRaw<int>(sql, id).ToListAsync();
        return ids.Count > 0 ? ids[0] : null;
    }

    private static int? MySqlErrorNumber(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is MySqlException mySqlException)
                return mySqlException.Number;
        }

        return null;
    }
}
