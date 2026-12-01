using Sportify.Application.DTOs.MembershipPlans;

namespace Sportify.Application.Interfaces;

public interface IMembershipPlanService
{
    Task<IEnumerable<MembershipPlanDto>> GetAllAsync();

    /// <summary>Los planes con cuántas membresías usa cada uno, para que el administrador sepa cuáles puede eliminar.</summary>
    Task<IEnumerable<MembershipPlanDto>> GetAllWithUsageAsync();

    Task<MembershipPlanDto> CreateAsync(SaveMembershipPlanDto dto);
    Task<MembershipPlanDto?> UpdateAsync(int id, SaveMembershipPlanDto dto);

    /// <summary>Activa o desactiva el plan. Siempre queda al menos uno activo. Devuelve false si el plan no existe.</summary>
    Task<bool> SetStatusAsync(int id, bool activo);

    /// <summary>
    /// Elimina un plan que ninguna membresía usa, si queda otro activo. Un plan con membresías solo se desactiva.
    /// Devuelve false si el plan no existe.
    /// </summary>
    Task<bool> DeleteAsync(int id);
}
