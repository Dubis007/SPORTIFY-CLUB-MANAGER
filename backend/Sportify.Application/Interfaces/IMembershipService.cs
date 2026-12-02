using Sportify.Application.DTOs.Memberships;

namespace Sportify.Application.Interfaces;

public interface IMembershipService
{
    Task<IEnumerable<PlanMembresiaDto>> GetPlansAsync();
    Task<IEnumerable<MembershipDto>> GetAllMembershipsAsync();
    Task<IEnumerable<MembershipDto>> GetMembershipsByUserAsync(int userId);
    Task<MembershipDto> CreateMembershipAsync(CreateMembershipDto dto);
    Task<MembershipDto> UpdateMembershipStatusAsync(int id, UpdateMembershipStatusDto dto);

    /// <summary>Cancela una membresía a petición de su titular; solo aplica a membresías propias activas o pendientes.</summary>
    Task<MembershipDto> CancelOwnMembershipAsync(int membershipId, int userId);

    /// <summary>Verifica si la membresía está al día para eliminarse o devuelve el monto pendiente en COP.</summary>
    Task<MembershipDeleteCheckDto?> GetDeleteCheckAsync(int membershipId);

    /// <summary>Elimina físicamente una membresía (exclusivo de ADMIN) conservando únicamente el registro en el Log Global de Auditoría.</summary>
    Task<bool> HardDeleteByAdminAsync(int membershipId, int adminUserId, string adminEmail);
}
