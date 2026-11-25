using Sportify.Domain.Entities;

namespace Sportify.Application.Interfaces;

public interface ITrainingRepository
{
    Task<List<Entrenamiento>> GetAllActiveAsync();
    Task<Entrenamiento?> GetByIdActiveAsync(int id);
    Task<Entrenamiento?> GetByIdAsync(int id);
    Task AddAsync(Entrenamiento entrenamiento);
    Task UpdateAsync(Entrenamiento entrenamiento);

    Task<List<Sede>> GetActiveSedesAsync();
    Task<Sede?> GetSedeByIdAsync(int sedeId);
    Task<List<Usuario>> GetActiveCoachesAsync();
    Task<Usuario?> GetActiveCoachByIdAsync(int usuarioId);
    Task<Usuario?> GetUserByIdAsync(int usuarioId);

    Task<List<Asistencia>> GetAsistenciasByEntrenamientoIdAsync(int entrenamientoId);
    Task<List<Asistencia>> GetAsistenciasByMonthAsync(int year, int month);
    Task<List<Usuario>> GetActiveMembersAsync();
    Task<bool> IsActiveMemberAsync(int usuarioId);
    Task<Asistencia?> GetAsistenciaAsync(int entrenamientoId, int usuarioId);
    Task AddAsistenciaAsync(Asistencia asistencia);
    Task SaveChangesAsync();
}
