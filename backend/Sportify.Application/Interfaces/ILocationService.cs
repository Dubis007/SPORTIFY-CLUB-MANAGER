using Sportify.Application.DTOs.Locations;

namespace Sportify.Application.Interfaces;

public interface ILocationService
{
    Task<IEnumerable<LocationDto>> GetAllAsync();
    Task<LocationDto> CreateAsync(SaveLocationDto dto);
    Task<LocationDto?> UpdateAsync(int id, SaveLocationDto dto);

    /// <summary>
    /// Activa o desactiva la sede. Si es ESCUELA o CLUB y se desactiva, traslada a todos sus deportistas a la otra
    /// sede oficial activa dentro de una transacción. Devuelve null si la sede no existe.
    /// </summary>
    Task<LocationStatusResultDto?> SetStatusAsync(int id, bool activo);

    /// <summary>Borra la sede si no tiene usuarios ni entrenamientos. ESCUELA y CLUB no se borran. False si no existe.</summary>
    Task<bool> DeleteAsync(int id);
}
