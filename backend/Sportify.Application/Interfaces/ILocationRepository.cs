using Sportify.Application.DTOs.Locations;
using Sportify.Domain.Entities;

namespace Sportify.Application.Interfaces;

public interface ILocationRepository
{
    Task<IEnumerable<LocationDto>> GetAllWithStatsAsync();
    Task<Sede?> GetByIdAsync(int id);
    Task<Sede?> GetOfficialSedeByCodeAsync(int clubId, string codigoOficial);
    Task<Sede> AddAsync(Sede sede);
    Task UpdateAsync(Sede sede);

    /// <summary>
    /// Desactiva una sede oficial y traslada en una transacción a todos sus deportistas (rol MIEMBRO, activos e inactivos)
    /// hacia la otra sede oficial activa, recalculando su modalidad y categoría. Devuelve el total trasladado.
    /// </summary>
    Task<int> DeactivateAndTransferAthletesAsync(Sede origen, Sede destino);

    /// <summary>Usuarios de cualquier rol o estado y entrenamientos, incluidos los borrados, que apuntan a la sede.</summary>
    Task<(int Usuarios, int Entrenamientos)> CountUsageAsync(int id);

    Task DeleteAsync(Sede sede);
}
