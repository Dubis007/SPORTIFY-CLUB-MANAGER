using Sportify.Application.DTOs.Payments;

namespace Sportify.Application.Interfaces;

public interface IAttendanceBillingService
{
    Task<IEnumerable<AttendanceBillingAuditItemDto>> GetMonthlyAuditAsync(
        int year,
        int month,
        string? search = null,
        string? categoria = null,
        int? usuarioId = null);

    Task<AttendanceBillingAuditItemDto> SettleMonthlyBillingAsync(
        int liquidadoPorId,
        SettleMonthlyAttendanceDto dto);
}
