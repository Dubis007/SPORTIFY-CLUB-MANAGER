using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Sportify.Application.Interfaces;

namespace Sportify.Infrastructure.Storage;

public class FileStorageService : IFileStorageService
{
    /// <summary>
    /// Carpeta por defecto de los comprobantes. Queda fuera de wwwroot para que ningún archivo subido
    /// pueda servirse como contenido estático: solo se entregan por el endpoint autenticado.
    /// </summary>
    public const string DefaultComprobantesPath = "App_Data/comprobantes";

    private readonly IConfiguration _configuration;

    public FileStorageService(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public static string ResolveBasePath(IConfiguration configuration)
    {
        var configured = configuration["StorageSettings:ComprobantesPath"];
        return string.IsNullOrWhiteSpace(configured) ? DefaultComprobantesPath : configured.Trim();
    }

    public async Task<string> SaveFileAsync(IFormFile file, string folder)
    {
        var basePath = ResolveBasePath(_configuration);
        var maxFileSizeMBStr = _configuration["StorageSettings:MaxFileSizeMB"] ?? "5";
        var allowedExtensionsStr = _configuration["StorageSettings:AllowedExtensions"] ?? ".jpg,.jpeg,.png,.pdf";

        if (!double.TryParse(maxFileSizeMBStr, out var maxFileSizeMB))
            maxFileSizeMB = Sportify.Application.Security.FileUploadValidator.DefaultMaxFileSizeMb;

        var allowedExtensions = allowedExtensionsStr
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(e => e.Trim().ToLowerInvariant())
            .ToHashSet();

        Sportify.Application.Security.FileUploadValidator.EnsureValid(file, maxFileSizeMB, allowedExtensions);
        var originalExtension = Path.GetExtension(Path.GetFileName(file.FileName))?.ToLowerInvariant() ?? string.Empty;

        // Generar nombre unico
        var uniqueFileName = $"{Guid.NewGuid()}{originalExtension}";

        var targetDirectory = Path.Combine(basePath, folder);
        try
        {
            Directory.CreateDirectory(targetDirectory);
            using var stream = new FileStream(Path.Combine(targetDirectory, uniqueFileName), FileMode.Create);
            await file.CopyToAsync(stream);
        }
        catch (UnauthorizedAccessException ex)
        {
            // La carpeta no tiene permisos de escritura: es un fallo del servidor, no de la sesión de quien sube el archivo
            throw new IOException("El servidor no pudo guardar el archivo.", ex);
        }

        return uniqueFileName;
    }

    public string GetFilePath(string filename)
    {
        var basePath = Path.GetFullPath(ResolveBasePath(_configuration));
        var fullPath = Path.GetFullPath(Path.Combine(basePath, filename));

        // La ruta relativa sale de la base de datos: se confirma que no escape de la carpeta de comprobantes
        var relative = Path.GetRelativePath(basePath, fullPath);
        var escapesBasePath = relative == ".."
            || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            || relative.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal)
            || Path.IsPathRooted(relative);

        if (escapesBasePath)
            throw new InvalidOperationException("La ruta del archivo solicitado no es válida.");

        return fullPath;
    }

    public bool DeleteFile(string filename)
    {
        var filePath = GetFilePath(filename);
        if (!File.Exists(filePath))
            return false;

        File.Delete(filePath);
        return true;
    }
}
