using Sportify.Domain.Entities;

namespace Sportify.Application.Interfaces;

public interface IEvaluationRepository
{
    Task<(List<EvaluacionCompetencia> Items, int Total)> GetPagedWithIncludesAsync(int skip, int take, int? evaluadoPorId);
    Task<List<EvaluacionCompetencia>> GetAllWithIncludesAsync();
    Task<List<InscripcionCompetencia>> GetInscripcionesOptionsAsync();
    Task<bool> ExistsByInscripcionIdAsync(int inscripcionId);

    /// <summary>Nulo si la inscripción no existe o es de una competencia eliminada.</summary>
    Task<InscripcionCompetencia?> GetInscripcionAsync(int inscripcionId);
    Task<EvaluacionCompetencia?> GetByIdAsync(int id);
    Task AddAsync(EvaluacionCompetencia evaluacion);
    Task UpdateAsync(EvaluacionCompetencia evaluacion);
    Task DeleteAsync(EvaluacionCompetencia evaluacion);
}
