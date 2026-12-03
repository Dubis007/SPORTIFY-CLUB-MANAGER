using Sportify.Application.DTOs.SuperAdmin;

namespace Sportify.Application.Interfaces;

public interface ISuperAdminService
{
    Task<SuperAdminPlatformOverviewDto> GetOverviewAsync();
    Task<ClubDetailedInspectionDto?> GetClubInspectionAsync(int clubId);
    Task<ClubLicenseSummaryDto> CreateClubAsync(CreateClubDto dto);
    Task<ClubLicenseSummaryDto> UpdateClubAsync(int clubId, UpdateClubLicenseDto dto);
    Task<ClubCascadeStatusResultDto> SetClubCascadeStatusAsync(int clubId, SetClubCascadeStatusDto dto);
    Task<ClubAdminAccountDto> CreateClubAdminAsync(int clubId, CreateClubAdminDto dto);
    Task<ClubAdminAccountDto> SetClubAdminStatusAsync(int clubId, int adminId, SetClubAdminStatusDto dto);
    Task ResetClubAdminPasswordAsync(int clubId, int adminId, ResetClubAdminPasswordDto dto);
    Task<IReadOnlyList<LicensePaymentDto>> GetLicensePaymentsAsync(int? clubId = null);
    Task<LicensePaymentDto> RegisterLicensePaymentAsync(
        int clubId,
        RegisterLicensePaymentDto dto,
        int superAdminUserId,
        string superAdminEmail);
}
