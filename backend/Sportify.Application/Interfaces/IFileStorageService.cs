using Microsoft.AspNetCore.Http;

namespace Sportify.Application.Interfaces;

public interface IFileStorageService
{
    Task<string> SaveFileAsync(IFormFile file, string folder);
    string GetFilePath(string filename);
    /// <summary>Borra el archivo si existe. Devuelve false si no estaba en el disco.</summary>
    bool DeleteFile(string filename);
}
