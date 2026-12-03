using Sportify.Application.DTOs.SuperAdmin;
using Sportify.Domain.Entities;

namespace Sportify.Application.Interfaces;

public interface ISuperAdminRepository
{
    Task<IReadOnlyList<Club>> GetAllClubsAsync();
    Task<Club?> GetClubByIdAsync(int clubId);
    Task<bool> ClubCodeExistsAsync(string codigo, int? excludeClubId = null);
    Task<bool> EmailExistsGlobalAsync(string correo);
    Task<Club> ProvisionClubWithDefaultsAsync(
        Club club,
        Sede sedeEscuela,
        Sede sedeClub,
        IReadOnlyList<PlanMembresia> planesIniciales,
        Usuario adminInicial);
    Task UpdateClubAsync(Club club);
    Task<(int TotalUsuarios, int TotalAdmins)> CountClubUsersAsync(int clubId);
    Task<Usuario?> GetClubAdminByIdAsync(int clubId, int adminId);
    Task<Usuario> CreateClubAdminAsync(int clubId, Usuario admin);
    Task UpdateUserAsync(Usuario usuario);
    Task<PagoLicenciaClub> AddLicensePaymentAsync(PagoLicenciaClub pago, Club clubActualizado);
    Task<IReadOnlyList<PagoLicenciaClub>> GetLicensePaymentsAsync(int? clubId = null);
    Task<SuperAdminPlatformOverviewDto> BuildOverviewAsync(DateTime hoyColombia);
    Task<ClubDetailedInspectionDto?> BuildClubInspectionAsync(int clubId, DateTime hoyColombia);
}
