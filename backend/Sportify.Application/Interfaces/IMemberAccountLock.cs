namespace Sportify.Application.Interfaces;

/// <summary>
/// Bloquea la cuenta de un titular (su fila y las de sus membresías) mientras se ejecuta una operación que mueve su
/// dinero o su estado: aprobar, rechazar o registrar un pago, cancelar, cambiar el estado o borrar una membresía.
/// Dos operaciones sobre el mismo titular se ejecutan una después de la otra, y cada una lee los datos que dejó la
/// anterior. Todo lo que escribe la operación se confirma junto o no se confirma.
/// </summary>
public interface IMemberAccountLock
{
    /// <summary>Bloquea la cuenta del titular indicado.</summary>
    Task<T> ForMemberAsync<T>(int usuarioId, Func<Task<T>> operation);

    /// <summary>
    /// Altas y cambios de cuentas uno a la vez. El documento repetido y el último administrador se comprueban antes de
    /// guardar, y dos peticiones simultáneas pasaban las dos la comprobación.
    /// </summary>
    Task<T> ForAccountsAsync<T>(Func<Task<T>> operation);

    /// <summary>
    /// Cambios del catálogo de planes uno a la vez. Desactivar o eliminar un plan comprueba antes de guardar que quede
    /// otro activo, y dos peticiones simultáneas sobre los dos últimos pasarían las dos la comprobación.
    /// </summary>
    Task<T> ForPlanCatalogAsync<T>(Func<Task<T>> operation);

    /// <summary>Bloquea la cuenta del titular de la membresía.</summary>
    Task<T> ForMembershipAsync<T>(int membresiaId, Func<Task<T>> operation);

    /// <summary>Bloquea la cuenta del titular de la membresía del pago o, si el pago no tiene membresía, la de quien pagó.</summary>
    Task<T> ForPaymentAsync<T>(int pagoId, Func<Task<T>> operation);
}
