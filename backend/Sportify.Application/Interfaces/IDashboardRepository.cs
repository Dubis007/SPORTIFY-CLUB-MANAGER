using Sportify.Domain.Entities;
using Sportify.Domain.Enums;

namespace Sportify.Application.Interfaces;

public interface IDashboardRepository
{
    Task<int> CountActiveUsersAsync();
    Task<int> CountActiveSportMembersAsync();
    Task<int> CountActiveMembersWithoutAttendanceSinceAsync(DateTime sinceUtc);
    /// <summary>Membresías de los deportistas activos, con su plan.</summary>
    Task<IReadOnlyList<Membresia>> GetActiveMembersMembershipsAsync();
    /// <summary>Liquidaciones mensuales de los deportistas activos.</summary>
    Task<IReadOnlyList<LiquidacionMensual>> GetActiveMembersSettlementsAsync();
    Task<int> CountPaymentsByStatusAsync(EstadoPago estado);
    Task<decimal> SumApprovedPaymentsSinceAsync(DateTime desde);
    Task<decimal> SumAllApprovedPaymentsAsync();
    Task<int> CountScheduledTrainingsAsync(DateTime desde);
    Task<int> CountActiveCompetitionsAsync(DateTime desde);
    Task<(int PresentCount, int TotalCount)> GetAttendanceTotalsAsync();
    Task<IReadOnlyList<(int Year, int Month, decimal TotalCOP)>> GetMonthlyApprovedPaymentsSinceAsync(DateTime desde);
    Task<IReadOnlyList<(int Year, int Month, int Count)>> GetMonthlyNewUsersSinceAsync(DateTime desde);
    Task<IReadOnlyList<(EstadoMembresia Estado, int Count)>> GetMembershipsGroupedByStatusAsync();
}
