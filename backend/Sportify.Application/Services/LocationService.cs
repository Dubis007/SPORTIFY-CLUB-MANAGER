using Sportify.Application.DTOs.Locations;
using Sportify.Application.Interfaces;
using Sportify.Application.Security;
using Sportify.Domain.Entities;
using Sportify.Domain.Rules;

namespace Sportify.Application.Services;

public class LocationService : ILocationService
{
    private readonly ILocationRepository _repository;

    public LocationService(ILocationRepository repository)
    {
        _repository = repository;
    }

    public async Task<IEnumerable<LocationDto>> GetAllAsync()
    {
        return await _repository.GetAllWithStatsAsync();
    }

    public async Task<LocationDto> CreateAsync(SaveLocationDto dto)
    {
        var sede = new Sede { CreadoEn = DateTime.UtcNow };
        Apply(sede, dto);

        var saved = await _repository.AddAsync(sede);
        return MapToDto(saved);
    }

    public async Task<LocationDto?> UpdateAsync(int id, SaveLocationDto dto)
    {
        var sede = await _repository.GetByIdAsync(id);
        if (sede == null) return null;

        if (!dto.Activo)
            EnsureCanBeDeactivated(sede);
        Apply(sede, dto);

        await _repository.UpdateAsync(sede);
        return MapToDto(sede);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var sede = await _repository.GetByIdAsync(id);
        if (sede == null) return false;

        EnsureCanBeDeactivated(sede);
        sede.Activo = false;
        await _repository.UpdateAsync(sede);
        return true;
    }

    private static void EnsureCanBeDeactivated(Sede sede)
    {
        if (SportifyCategoryRules.IsOfficialSede(sede.Id))
            throw new InvalidOperationException($"'{sede.Nombre}' es una modalidad oficial del club y siempre está habilitada.");
    }

    private static void Apply(Sede sede, SaveLocationDto dto)
    {
        sede.Nombre = XssSanitizer.ValidateAndSanitize(dto.Nombre, nameof(dto.Nombre));
        sede.Direccion = XssSanitizer.ValidateAndSanitize(dto.Direccion, nameof(dto.Direccion));
        sede.Ciudad = XssSanitizer.ValidateAndSanitize(dto.Ciudad, nameof(dto.Ciudad));
        sede.Telefono = XssSanitizer.ValidateAndSanitizeOptional(dto.Telefono, nameof(dto.Telefono));
        sede.Activo = dto.Activo;
    }

    private static LocationDto MapToDto(Sede s) => new()
    {
        Id = s.Id,
        Nombre = s.Nombre,
        Direccion = s.Direccion,
        Ciudad = s.Ciudad,
        Telefono = s.Telefono,
        Activo = s.Activo,
        CreadoEn = s.CreadoEn
    };
}
