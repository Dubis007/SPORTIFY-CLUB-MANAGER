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

        var desactivaOficial = !dto.Activo && SportifyCategoryRules.IsOfficialSede(sede);
        Sede? destino = null;
        if (desactivaOficial)
            destino = await RequireOtherOfficialSedeActiveAsync(sede);

        var estabaActiva = sede.Activo;
        Apply(sede, dto);

        if (desactivaOficial && estabaActiva && destino is not null)
        {
            var trasladados = await _repository.DeactivateAndTransferAthletesAsync(sede, destino);
            var resultado = MapToDto(sede);
            resultado.DeportistasTrasladados = trasladados;
            resultado.SedeDestinoId = destino.Id;
            resultado.SedeDestinoNombre = destino.Nombre;
            return resultado;
        }

        await _repository.UpdateAsync(sede);
        return MapToDto(sede);
    }

    public async Task<LocationStatusResultDto?> SetStatusAsync(int id, bool activo)
    {
        var sede = await _repository.GetByIdAsync(id);
        if (sede == null) return null;

        if (!activo && SportifyCategoryRules.IsOfficialSede(sede))
        {
            var destino = await RequireOtherOfficialSedeActiveAsync(sede);
            if (!sede.Activo)
            {
                return new LocationStatusResultDto
                {
                    Id = sede.Id,
                    Nombre = sede.Nombre,
                    Activo = false,
                    DeportistasTrasladados = 0,
                    SedeDestinoId = destino.Id,
                    SedeDestinoNombre = destino.Nombre
                };
            }

            var trasladados = await _repository.DeactivateAndTransferAthletesAsync(sede, destino);
            return new LocationStatusResultDto
            {
                Id = sede.Id,
                Nombre = sede.Nombre,
                Activo = false,
                DeportistasTrasladados = trasladados,
                SedeDestinoId = destino.Id,
                SedeDestinoNombre = destino.Nombre
            };
        }

        sede.Activo = activo;
        await _repository.UpdateAsync(sede);
        return new LocationStatusResultDto
        {
            Id = sede.Id,
            Nombre = sede.Nombre,
            Activo = activo,
            DeportistasTrasladados = 0
        };
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var sede = await _repository.GetByIdAsync(id);
        if (sede == null) return false;

        if (SportifyCategoryRules.IsOfficialSede(sede))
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

    private async Task<Sede> RequireOtherOfficialSedeActiveAsync(Sede sede)
    {
        var otroCodigo = SportifyCategoryRules.GetOtherOfficialCode(sede);
        var destino = await _repository.GetOfficialSedeByCodeAsync(sede.ClubId, otroCodigo);
        if (destino is null && sede.ClubId <= Club.DefaultClubId && SportifyCategoryRules.IsOfficialSede(sede.Id))
        {
            var destinoId = SportifyCategoryRules.GetOtherOfficialSedeId(sede.Id);
            destino = await _repository.GetByIdAsync(destinoId);
        }

        if (destino is null || !destino.Activo)
        {
            var nombreDestino = destino?.Nombre ?? otroCodigo;
            throw new InvalidOperationException(
                $"No se puede desactivar '{sede.Nombre}' porque '{nombreDestino}' está inactiva. " +
                "Siempre debe permanecer activa al menos una sede oficial (ESCUELA o CLUB).");
        }

        return destino;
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
        ClubId = s.ClubId,
        CodigoOficial = s.CodigoOficial,
        Nombre = s.Nombre,
        Direccion = s.Direccion,
        Ciudad = s.Ciudad,
        Telefono = s.Telefono,
        Activo = s.Activo,
        CreadoEn = s.CreadoEn
    };
}
