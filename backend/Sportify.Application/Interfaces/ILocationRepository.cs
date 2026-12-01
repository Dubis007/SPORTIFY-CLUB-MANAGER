using Sportify.Application.DTOs.Locations;
using Sportify.Domain.Entities;

namespace Sportify.Application.Interfaces;

public interface ILocationRepository
{
    Task<IEnumerable<LocationDto>> GetAllWithStatsAsync();
    Task<Sede?> GetByIdAsync(int id);
    Task<Sede> AddAsync(Sede sede);
    Task UpdateAsync(Sede sede);

    /// <summary>Usuarios de cualquier rol o estado y entrenamientos, incluidos los borrados, que apuntan a la sede.</summary>
    Task<(int Usuarios, int Entrenamientos)> CountUsageAsync(int id);

    Task DeleteAsync(Sede sede);
}
