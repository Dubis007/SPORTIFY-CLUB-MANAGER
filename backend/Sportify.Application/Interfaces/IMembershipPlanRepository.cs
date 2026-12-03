namespace Sportify.Application.Interfaces;

using Sportify.Domain.Entities;
using System.Collections.Generic;
using System.Threading.Tasks;

public interface IMembershipPlanRepository
{
    Task<IEnumerable<PlanMembresia>> GetAllAsync();
    Task<PlanMembresia?> GetByIdAsync(int id);
    Task<PlanMembresia> AddAsync(PlanMembresia plan);
    Task UpdateAsync(PlanMembresia plan);

    /// <summary>Membresías de cualquier estado o titular que usan cada plan. Un plan sin ninguna no aparece.</summary>
    Task<IReadOnlyDictionary<int, int>> CountMembershipsByPlanAsync();

    /// <summary>Membresías de cualquier estado o titular que usan el plan: mientras haya alguna no se puede eliminar.</summary>
    Task<int> CountMembershipsAsync(int id);

    /// <summary>Si queda algún plan activo distinto del indicado.</summary>
    Task<bool> HasOtherActivePlanAsync(int id);

    /// <summary>Borra el plan. Si una membresía lo usa, lo rechaza con el motivo.</summary>
    Task DeleteAsync(PlanMembresia plan);

    /// <summary>
    /// Congela las condiciones anteriores del plan en las membresías heredadas que aún no tenían copia pactada,
    /// para que editar el plan solo afecte a membresías nuevas.
    /// </summary>
    Task SnapshotLegacyMembershipsAsync(int planId, decimal precioAnteriorCOP, int duracionAnteriorDias);
}
