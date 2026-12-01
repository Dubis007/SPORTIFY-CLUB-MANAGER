using System.Data;
using Microsoft.EntityFrameworkCore;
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

    private readonly SportifyDbContext _context;

    public MemberAccountLock(SportifyDbContext context)
    {
        _context = context;
    }

    public Task<T> ForMemberAsync<T>(int usuarioId, Func<Task<T>> operation) =>
        RunAsync(() => LockAccountAsync(usuarioId), operation);

    // Las filas de los roles no cambian: sirven de turno para que las altas y los cambios de cuentas pasen de a uno
    public Task<T> ForAccountsAsync<T>(Func<Task<T>> operation) =>
        RunAsync(
            () => _context.Database.SqlQueryRaw<int>("SELECT Id AS Value FROM Roles ORDER BY Id FOR UPDATE").ToListAsync(),
            operation);

    // Las filas de los planes sirven de turno: desactivar o eliminar uno comprueba que quede otro activo
    public Task<T> ForPlanCatalogAsync<T>(Func<Task<T>> operation) =>
        RunAsync(
            () => _context.Database.SqlQueryRaw<int>("SELECT Id AS Value FROM PlanesMembresia ORDER BY Id FOR UPDATE").ToListAsync(),
            operation,
            "Otro cambio en los planes sigue en curso. Espera unos segundos e intenta de nuevo.");

    public Task<T> ForMembershipAsync<T>(int membresiaId, Func<Task<T>> operation) =>
        RunAsync(
            async () => await LockAccountAsync(
                await FirstIdAsync("SELECT UsuarioId AS Value FROM Membresias WHERE Id = {0}", membresiaId)),
            operation);

    public Task<T> ForPaymentAsync<T>(int pagoId, Func<Task<T>> operation) =>
        RunAsync(
            async () => await LockAccountAsync(await FirstIdAsync(
                """
                SELECT COALESCE(m.UsuarioId, p.UsuarioId) AS Value
                FROM Pagos p LEFT JOIN Membresias m ON m.Id = p.MembresiaId
                WHERE p.Id = {0}
                """,
                pagoId)),
            operation);

    private async Task<T> RunAsync<T>(
        Func<Task> lockRows,
        Func<Task<T>> operation,
        string busyMessage = "Otra operación sobre esta cuenta sigue en curso. Espera unos segundos e intenta de nuevo.")
    {
        // Una operación que ya corre dentro de otra se suma a su transacción
        if (_context.Database.CurrentTransaction is not null)
        {
            await lockRows();
            return await operation();
        }

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await RunInTransactionAsync(lockRows, operation);
            }
            catch (Exception ex) when (MySqlErrors.NumberOf(ex) == MySqlErrors.Deadlock && attempt < MaxAttempts)
            {
                // La base deshizo esta transacción para liberar a la otra: se repite completa
            }
            catch (Exception ex) when (MySqlErrors.NumberOf(ex) is MySqlErrors.Deadlock or MySqlErrors.LockWaitTimeout)
            {
                throw new InvalidOperationException(busyMessage, ex);
            }
        }
    }

    private async Task<T> RunInTransactionAsync<T>(Func<Task> lockRows, Func<Task<T>> operation)
    {
        // READ COMMITTED: cada lectura posterior al bloqueo ve lo último confirmado, y no una foto anterior a la espera
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        try
        {
            await lockRows();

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
}
