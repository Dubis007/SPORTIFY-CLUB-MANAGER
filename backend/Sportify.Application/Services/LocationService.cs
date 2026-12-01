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

    public async Task<bool> SetStatusAsync(int id, bool activo)
    {
        var sede = await _repository.GetByIdAsync(id);
        if (sede == null) return false;

        if (!activo)
            EnsureCanBeDeactivated(sede);
        sede.Activo = activo;

        await _repository.UpdateAsync(sede);
        return true;
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var sede = await _repository.GetByIdAsync(id);
        if (sede == null) return false;

        if (SportifyCategoryRules.IsOfficialSede(sede.Id))
        {
            throw new InvalidOperationException(
                $"'{sede.Nombre}' es una modalidad oficial del club: de ella salen las categorías, la promoción y los carnets, así que no se puede eliminar.");
        }

        // Las claves foráneas no borran en cascada: sin este aviso la base rechazaría el borrado
        var (usuarios, entrenamientos) = await _repository.CountUsageAsync(id);
        var vinculos = new List<string>();
        if (usuarios > 0) vinculos.Add($"{usuarios} usuario(s)");
        if (entrenamientos > 0) vinculos.Add($"{entrenamientos} entrenamiento(s)");
        if (vinculos.Count > 0)
        {
            throw new InvalidOperationException(
                $"No se puede eliminar la sede '{sede.Nombre}' porque tiene {string.Join(" y ", vinculos)} en su historial. " +
                "Desactívela para conservar el historial.");
        }

        await _repository.DeleteAsync(sede);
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
