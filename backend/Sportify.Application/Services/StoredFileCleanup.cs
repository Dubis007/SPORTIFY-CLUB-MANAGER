using Sportify.Application.Interfaces;

namespace Sportify.Application.Services;

/// <summary>
/// Borra del disco los comprobantes y fotos del carnet cuyo registro se eliminó o se reemplazó. Antes quedaban
/// guardados para siempre: en la prueba, tras el borrado físico de una membresía el PDF del comprobante seguía en
/// App_Data/comprobantes/receipts.
/// </summary>
public static class StoredFileCleanup
{
    /// <summary>Carpeta de los comprobantes; los registros antiguos guardaban solo el nombre del archivo.</summary>
    public const string ReceiptsFolder = "receipts";

    /// <summary>
    /// Se llama después de guardar en la base de datos. Un archivo que no se puede borrar (bloqueado, ruta fuera de
    /// la carpeta permitida) no deshace la operación ni la convierte en un 500: se cuenta en <c>Fallidos</c>.
    /// </summary>
    public static (int Borrados, int Fallidos) DeleteStoredFiles(IFileStorageService? storage, IEnumerable<string?> rutas)
    {
        if (storage is null)
            return (0, 0);

        var borrados = 0;
        var fallidos = 0;
        foreach (var ruta in rutas
                     .Where(r => !string.IsNullOrWhiteSpace(r))
                     .Select(r => r!.Trim())
                     .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var borrado = storage.DeleteFile(ruta);
                if (!borrado && !ruta.Contains('/') && !ruta.Contains('\\'))
                    borrado = storage.DeleteFile($"{ReceiptsFolder}/{ruta}");

                if (borrado)
                    borrados++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
            {
                fallidos++;
            }
        }

        return (borrados, fallidos);
    }
}
