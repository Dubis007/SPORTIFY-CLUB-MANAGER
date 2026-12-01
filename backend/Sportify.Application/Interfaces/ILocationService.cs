using Sportify.Application.DTOs.Locations;

namespace Sportify.Application.Interfaces;

public interface ILocationService
{
    Task<IEnumerable<LocationDto>> GetAllAsync();
    Task<LocationDto> CreateAsync(SaveLocationDto dto);
    Task<LocationDto?> UpdateAsync(int id, SaveLocationDto dto);

    /// <summary>Activa o desactiva la sede. ESCUELA y CLUB no se desactivan. False si no existe.</summary>
    Task<bool> SetStatusAsync(int id, bool activo);

    /// <summary>Borra la sede si no tiene usuarios ni entrenamientos. ESCUELA y CLUB no se borran. False si no existe.</summary>
    Task<bool> DeleteAsync(int id);
}
