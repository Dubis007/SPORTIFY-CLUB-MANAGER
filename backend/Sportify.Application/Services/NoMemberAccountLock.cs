using Sportify.Application.Interfaces;

namespace Sportify.Application.Services;

/// <summary>
/// Ejecuta la operación sin bloquear. Es para construir los servicios sin base de datos (pruebas unitarias): en la API
/// se registra el bloqueo real, MemberAccountLock.
/// </summary>
public sealed class NoMemberAccountLock : IMemberAccountLock
{
    public static readonly NoMemberAccountLock Instance = new();

    private NoMemberAccountLock()
    {
    }

    public Task<T> ForMemberAsync<T>(int usuarioId, Func<Task<T>> operation) => operation();

    public Task<T> ForAccountsAsync<T>(Func<Task<T>> operation) => operation();

    public Task<T> ForPlanCatalogAsync<T>(Func<Task<T>> operation) => operation();

    public Task<T> ForMembershipAsync<T>(int membresiaId, Func<Task<T>> operation) => operation();

    public Task<T> ForPaymentAsync<T>(int pagoId, Func<Task<T>> operation) => operation();
}
