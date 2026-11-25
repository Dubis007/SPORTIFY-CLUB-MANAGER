using Sportify.Application.DTOs.Registrations;
using Sportify.Application.Interfaces;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Domain.Time;

namespace Sportify.Application.Services;

public class RegistrationService : IRegistrationService
{
    private readonly IRegistrationRepository _repository;
    private readonly IMemberAccountLock _accountLock;

    public RegistrationService(IRegistrationRepository repository, IMemberAccountLock? accountLock = null)
    {
        _repository = repository;
        _accountLock = accountLock ?? NoMemberAccountLock.Instance;
    }

    public async Task<IEnumerable<RegistrationDto>> GetAllAsync()
    {
        return await _repository.GetAllAsync();
    }

    public async Task<RegistrationOptionsDto> GetOptionsAsync()
    {
        return await _repository.GetOptionsAsync();
    }

    /// <summary>Con la cuenta bloqueada: la misma convocatoria enviada dos veces fallaba por el índice único.</summary>
    public Task<RegistrationDto?> CreateAsync(SaveRegistrationDto dto) =>
        _accountLock.ForMemberAsync(dto.UsuarioId, () => CreateLockedAsync(dto));

    private async Task<RegistrationDto?> CreateLockedAsync(SaveRegistrationDto dto)
    {
        // Una competencia inexistente terminaba en un 500 por la clave foránea, y se podía convocar a un entrenador
        if (!await _repository.CompetitionExistsAsync(dto.CompetenciaId))
            throw new KeyNotFoundException("La competencia no existe o se eliminó del calendario.");
        if (!await _repository.IsActiveMemberAsync(dto.UsuarioId))
            throw new InvalidOperationException("Solo se convoca a deportistas activos.");

        var exists = await _repository.ExistsAsync(dto.UsuarioId, dto.CompetenciaId);
        if (exists) return null;

        // El personal convoca; la inscripción nace PENDIENTE y solo el deportista la confirma al aceptar (RF-10).
        var entity = new InscripcionCompetencia
        {
            CompetenciaId = dto.CompetenciaId,
            UsuarioId = dto.UsuarioId,
            Estado = EstadoInscripcion.PENDIENTE,
            FechaInscripcion = ColombiaClock.Now
        };

        await _repository.AddAsync(entity);
        return MapToDto(entity);
    }

    /// <inheritdoc/>
    public Task<RegistrationDto> RespondToInvitationAsync(int registrationId, int userId, bool accept) =>
        _accountLock.ForMemberAsync(userId, () => RespondToInvitationLockedAsync(registrationId, userId, accept));

    // Bloqueada: aceptar y rechazar a la vez respondía bien a las dos y quedaba la última en guardar
    private async Task<RegistrationDto> RespondToInvitationLockedAsync(int registrationId, int userId, bool accept)
    {
        var inscripcion = await _repository.GetByIdAsync(registrationId);

        // Misma respuesta si no existe o si es de otro deportista: no se revelan convocatorias ajenas.
        if (inscripcion == null || inscripcion.UsuarioId != userId)
            throw new KeyNotFoundException("Convocatoria no encontrada.");

        if (inscripcion.Estado != EstadoInscripcion.PENDIENTE)
            throw new InvalidOperationException("La convocatoria ya fue respondida y no admite cambios.");

        if (accept)
        {
            var tieneMembresiaActiva = await _repository.HasActiveMembershipAsync(userId);
            if (!tieneMembresiaActiva)
                throw new InvalidOperationException(
                    "Para aceptar la convocatoria necesitas una membresía activa (RN-03).");

            inscripcion.Estado = EstadoInscripcion.CONFIRMADA;
        }
        else
        {
            inscripcion.Estado = EstadoInscripcion.CANCELADA;
        }

        await _repository.UpdateAsync(inscripcion);
        return MapToDto(inscripcion);
    }

    public async Task<RegistrationDto?> UpdateAsync(int id, SaveRegistrationDto dto)
    {
        var existing = await _repository.GetByIdAsync(id);
        if (existing == null) return null;

        existing.Estado = dto.Estado;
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

    private static RegistrationDto MapToDto(InscripcionCompetencia i) => new()
    {
        Id = i.Id,
        CompetenciaId = i.CompetenciaId,
        UsuarioId = i.UsuarioId,
        Estado = i.Estado,
        FechaInscripcion = i.FechaInscripcion
    };
}
