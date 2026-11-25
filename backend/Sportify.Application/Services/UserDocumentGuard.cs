using Sportify.Application.Interfaces;

namespace Sportify.Application.Services;

/// <summary>Un número de documento no se repite entre cuentas.</summary>
internal static class UserDocumentGuard
{
    /// <summary>Antes se aceptaba el mismo número en dos cuentas y no había cómo saber de quién era la deuda o el carnet.</summary>
    public static async Task EnsureDocumentIsFreeAsync(
        this IUserRepository repository,
        string numeroDocumento,
        int? excludeId = null)
    {
        if (await repository.DocumentExistsAsync(numeroDocumento, excludeId))
            throw new InvalidOperationException($"El documento {numeroDocumento} ya está registrado en otra cuenta.");
    }
}
