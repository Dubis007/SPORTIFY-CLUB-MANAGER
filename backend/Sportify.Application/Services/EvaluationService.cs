using Sportify.Application.DTOs.Common;
using Sportify.Application.DTOs.Evaluations;
using Sportify.Application.Interfaces;
using Sportify.Application.Security;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Domain.Time;

namespace Sportify.Application.Services;

public class EvaluationService : IEvaluationService
{
    public static readonly IReadOnlyList<PresetObservationDto> OfficialPresetObservations =
    [
        new() { Id = 1, Texto = "Practicar salida y reacción (explosividad en los primeros metros)." },
        new() { Id = 2, Texto = "Mejorar técnica en recta (empuje lateral y recuperación)." },
        new() { Id = 3, Texto = "Perfeccionar trenzado en curva (inclinación y cruce de pies sin perder velocidad)." },
        new() { Id = 4, Texto = "Trabajar más fondo (resistencia aeróbica para pruebas largas)." },
        new() { Id = 5, Texto = "Potenciar remate final (sprint y cierre en los últimos metros)." },
        new() { Id = 6, Texto = "Mejorar ubicación en pelotón (táctica, adelantamientos y evitar encerrarse)." },
        new() { Id = 7, Texto = "Mantener postura básica (flexión de rodillas y centro de gravedad bajo)." },
        new() { Id = 8, Texto = "Aumentar velocidad de punta (frecuencia de paso y cadencia)." },
        new() { Id = 9, Texto = "Controlar ritmos de carrera (dosificar energía y no desgastarse antes de tiempo)." },
        new() { Id = 10, Texto = "Fortalecer potencia y estabilidad (trabajo físico fuera de pista y control de tobillo)." }
    ];

    private readonly IEvaluationRepository _repository;
    private readonly IMemberAccountLock _accountLock;

    public EvaluationService(IEvaluationRepository repository, IMemberAccountLock? accountLock = null)
    {
        _repository = repository;
        _accountLock = accountLock ?? NoMemberAccountLock.Instance;
    }

    public IReadOnlyList<PresetObservationDto> GetPresetObservations() => OfficialPresetObservations;

    public static (bool IsValid, string ErrorMessage, int? PresetId, string TipoObservacion, string TextoFinal) ValidateExclusiveObservation(
        SaveEvaluationDto dto)
    {
        var hasPreset = dto.ObservacionPredeterminadaId.HasValue;
        var rawCustom = !string.IsNullOrWhiteSpace(dto.ObservacionPropia)
            ? dto.ObservacionPropia
            : dto.Comentarios;
        var hasCustom = !string.IsNullOrWhiteSpace(rawCustom);

        // Regla excluyente 1 de 2 (XOR): debe elegir 1 predeterminada O redactar 1 propia, nunca ambas ni vacío
        if (hasPreset && hasCustom)
        {
            return (
                false,
                "Regla de selección excluyente (1 de 2): debe elegir únicamente una observación predeterminada O redactar una observación propia, pero no ambas simultáneamente.",
                null,
                string.Empty,
                string.Empty);
        }

        if (!hasPreset && !hasCustom)
        {
            return (
                false,
                "La observación post-competencia es obligatoria (regla 1 de 2): elija una de las 10 observaciones predeterminadas o escriba una observación propia.",
                null,
                string.Empty,
                string.Empty);
        }

        if (hasPreset)
        {
            var preset = OfficialPresetObservations.FirstOrDefault(p => p.Id == dto.ObservacionPredeterminadaId!.Value);
            if (preset is null)
            {
                return (
                    false,
                    $"El ID de observación predeterminada ({dto.ObservacionPredeterminadaId}) no existe. Valores válidos: 1 al 10.",
                    null,
                    string.Empty,
                    string.Empty);
            }

            return (true, string.Empty, preset.Id, "PREDETERMINADA", preset.Texto);
        }

        var cleanCustom = XssSanitizer.ValidateAndSanitize(rawCustom!, nameof(dto.ObservacionPropia));
        return (true, string.Empty, null, "PROPIA", cleanCustom);
    }

    public async Task<PagedResult<EvaluationDto>> GetPagedAsync(PaginationParams pagination, int? evaluadoPorId)
    {
        var (evals, total) = await _repository.GetPagedWithIncludesAsync(pagination.Skip, pagination.PageSize, evaluadoPorId);
        var items = evals.Select(MapToDto).ToList();

        return new PagedResult<EvaluationDto>
        {
            Items = items,
            Page = pagination.Page,
            PageSize = pagination.PageSize,
            TotalCount = total
        };
    }

    public async Task<IEnumerable<EvaluationDto>> GetAllAsync()
    {
        var evals = await _repository.GetAllWithIncludesAsync();
        return evals.Select(MapToDto).OrderByDescending(e => e.EvaluadoEn).ToList();
    }

    public async Task<IEnumerable<EvaluationOptionDto>> GetOptionsAsync()
    {
        var inscripciones = await _repository.GetInscripcionesOptionsAsync();
        return inscripciones.Select(i => new EvaluationOptionDto
        {
            Id = i.Id,
            UsuarioNombre = $"{i.Usuario?.Nombre} {i.Usuario?.Apellido}".Trim(),
            CompetenciaNombre = i.Competencia?.Nombre ?? string.Empty,
            FechaInicio = i.Competencia?.FechaInicio ?? DateTime.MinValue
        }).OrderByDescending(i => i.FechaInicio).ToList();
    }

    public async Task<(bool IsSuccess, string ErrorMessage, EvaluationDto? Evaluation)> CreateAsync(SaveEvaluationDto dto, int currentUserId)
    {
        // Las mismas que ofrece el formulario: quien no confirmó no compitió
        var inscripcion = await _repository.GetInscripcionAsync(dto.InscripcionId);
        if (inscripcion is not { Estado: EstadoInscripcion.CONFIRMADA or EstadoInscripcion.PAGO })
            return (false, "Solo se evalúa a quien confirmó su participación en la competencia.", null);

        // Bloqueada: dos evaluaciones simultáneas de la misma inscripción chocaban con el índice único
        return await _accountLock.ForMemberAsync(inscripcion.UsuarioId, () => CreateLockedAsync(dto, currentUserId));
    }

    private async Task<(bool IsSuccess, string ErrorMessage, EvaluationDto? Evaluation)> CreateLockedAsync(
        SaveEvaluationDto dto,
        int currentUserId)
    {
        var exists = await _repository.ExistsByInscripcionIdAsync(dto.InscripcionId);
        if (exists)
            return (false, "Esta inscripción ya tiene una evaluación.", null);

        var (isValid, errorMsg, presetId, tipoObs, textoFinal) = ValidateExclusiveObservation(dto);
        if (!isValid)
            return (false, errorMsg, null);

        var entity = new EvaluacionCompetencia
        {
            InscripcionId = dto.InscripcionId,
            Puntaje = dto.Puntaje,
            Posicion = dto.Posicion,
            Desempeno = XssSanitizer.ValidateAndSanitizeOptional(dto.Desempeno, nameof(dto.Desempeno)),
            ObservacionPredeterminadaId = presetId,
            TipoObservacion = tipoObs,
            Comentarios = textoFinal,
            EvaluadoPorId = currentUserId > 0 ? currentUserId : 1,
            EvaluadoEn = ColombiaClock.Now
        };

        await _repository.AddAsync(entity);
        return (true, string.Empty, MapToDto(entity));
    }

    public async Task<EvaluationDto?> UpdateAsync(int id, SaveEvaluationDto dto)
    {
        var existing = await _repository.GetByIdAsync(id);
        if (existing == null) return null;

        var (isValid, errorMsg, presetId, tipoObs, textoFinal) = ValidateExclusiveObservation(dto);
        if (!isValid)
            throw new InvalidOperationException(errorMsg);

        existing.Puntaje = dto.Puntaje;
        existing.Posicion = dto.Posicion;
        existing.Desempeno = XssSanitizer.ValidateAndSanitizeOptional(dto.Desempeno, nameof(dto.Desempeno));
        existing.ObservacionPredeterminadaId = presetId;
        existing.TipoObservacion = tipoObs;
        existing.Comentarios = textoFinal;

        await _repository.UpdateAsync(existing);
        return MapToDto(existing);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var existing = await _repository.GetByIdAsync(id);
        if (existing == null) return false;

        await _repository.DeleteAsync(existing);
        return true;
    }

    private static EvaluationDto MapToDto(EvaluacionCompetencia e) => new()
    {
        Id = e.Id,
        InscripcionId = e.InscripcionId,
        Puntaje = e.Puntaje,
        Posicion = e.Posicion,
        Desempeno = e.Desempeno,
        ObservacionPredeterminadaId = e.ObservacionPredeterminadaId,
        TipoObservacion = e.TipoObservacion,
        Comentarios = e.Comentarios,
        EvaluadoEn = e.EvaluadoEn,
        EvaluadoPorId = e.EvaluadoPorId,
        UsuarioNombre = $"{e.Inscripcion?.Usuario?.Nombre} {e.Inscripcion?.Usuario?.Apellido}".Trim(),
        CompetenciaNombre = e.Inscripcion?.Competencia?.Nombre ?? string.Empty
    };
}
