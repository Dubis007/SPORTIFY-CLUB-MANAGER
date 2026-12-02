using Sportify.Application.DTOs;
using Sportify.Application.DTOs.Competitions;
using Sportify.Application.Interfaces;
using Sportify.Application.Security;
using Sportify.Domain.Entities;
using Sportify.Domain.Rules;
using Sportify.Domain.Time;

namespace Sportify.Application.Services;

public class CompetitionService : ICompetitionService
{
    private readonly ICompetitionRepository _repository;

    public CompetitionService(ICompetitionRepository repository)
    {
        _repository = repository;
    }

    public async Task<IEnumerable<CompetitionDto>> GetAllAsync()
    {
        var competitions = await _repository.GetAllAsync();
        return competitions.Select(MapToDto);
    }

    public async Task<CompetitionDto> CreateAsync(SaveCompetitionDto dto)
    {
        ValidateCost(dto.CostoInscripcionCOP);
        ClubDateRules.EnsureSchedule(dto.FechaInicio, dto.FechaFin);

        var entity = new Competencia
        {
            Nombre = XssSanitizer.ValidateAndSanitize(dto.Nombre, nameof(dto.Nombre)),
            Descripcion = XssSanitizer.ValidateAndSanitizeOptional(dto.Descripcion, nameof(dto.Descripcion)) ?? string.Empty,
            FechaInicio = dto.FechaInicio,
            FechaFin = dto.FechaFin,
            Ubicacion = XssSanitizer.ValidateAndSanitize(dto.Ubicacion, nameof(dto.Ubicacion)),
            CostoInscripcionCOP = dto.CostoInscripcionCOP,
            CreadoEn = ColombiaClock.Now
        };

        await _repository.AddAsync(entity);
        return MapToDto(entity);
    }

    public async Task<CompetitionDto?> UpdateAsync(int id, SaveCompetitionDto dto)
    {
        var existing = await _repository.GetByIdAsync(id);
        if (existing == null || existing.EliminadoEn != null) return null;

        ValidateCost(dto.CostoInscripcionCOP);
        ClubDateRules.EnsureSchedule(dto.FechaInicio, dto.FechaFin);

        existing.Nombre = XssSanitizer.ValidateAndSanitize(dto.Nombre, nameof(dto.Nombre));
        existing.Descripcion = XssSanitizer.ValidateAndSanitizeOptional(dto.Descripcion, nameof(dto.Descripcion)) ?? string.Empty;
        existing.FechaInicio = dto.FechaInicio;
        existing.FechaFin = dto.FechaFin;
        existing.Ubicacion = XssSanitizer.ValidateAndSanitize(dto.Ubicacion, nameof(dto.Ubicacion));
        existing.CostoInscripcionCOP = dto.CostoInscripcionCOP;

        await _repository.UpdateAsync(existing);
        return MapToDto(existing);
    }

    private static void ValidateCost(decimal costoInscripcionCOP)
    {
        if (costoInscripcionCOP < (decimal)MoneyLimits.MinPaymentCOP || costoInscripcionCOP > (decimal)MoneyLimits.MaxCOP)
            throw new ArgumentException(MoneyLimits.CompetitionCostMessage, nameof(SaveCompetitionDto.CostoInscripcionCOP));
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var existing = await _repository.GetByIdAsync(id);
        if (existing == null || existing.EliminadoEn != null) return false;

        existing.EliminadoEn = ColombiaClock.Now;
        await _repository.UpdateAsync(existing);
        return true;
    }

    private static CompetitionDto MapToDto(Competencia c) => new()
    {
        Id = c.Id,
        Nombre = c.Nombre,
        Descripcion = c.Descripcion,
        FechaInicio = c.FechaInicio,
        FechaFin = c.FechaFin,
        Ubicacion = c.Ubicacion,
        CostoInscripcionCOP = c.CostoInscripcionCOP,
        CreadoEn = c.CreadoEn
    };
}
