using Sportify.Domain.Enums;

namespace Sportify.Application.Interfaces;

public interface IDashboardRepository
{
    Task<int> CountActiveUsersAsync();
    Task<int> CountActiveSportMembersAsync();
    Task<int> CountActiveMembersWithoutAttendanceSinceAsync(DateTime sinceUtc);
    Task<int> CountMembershipsByStatusAsync(EstadoMembresia estado);
    /// <summary>Membresías activas cuyo periodo sin pagar más antiguo terminó desde <paramref name="desde"/> y antes de <paramref name="hasta"/>.</summary>
    Task<int> CountActiveMembershipsEndedBetweenAsync(DateTime desde, DateTime hasta);
    Task<int> CountPaymentsByStatusAsync(EstadoPago estado);
    Task<decimal> SumApprovedPaymentsSinceAsync(DateTime fromUtc);
    Task<decimal> SumAllApprovedPaymentsAsync();
    Task<int> CountScheduledTrainingsAsync(DateTime fromUtc);
    Task<int> CountActiveCompetitionsAsync(DateTime fromUtc);
    Task<(int PresentCount, int TotalCount)> GetAttendanceTotalsAsync();
    Task<IReadOnlyList<(int Year, int Month, decimal TotalCOP)>> GetMonthlyApprovedPaymentsSinceAsync(DateTime fromUtc);
    Task<IReadOnlyList<(int Year, int Month, int Count)>> GetMonthlyNewUsersSinceAsync(DateTime fromUtc);
    Task<IReadOnlyList<(EstadoMembresia Estado, int Count)>> GetMembershipsGroupedByStatusAsync();
}
