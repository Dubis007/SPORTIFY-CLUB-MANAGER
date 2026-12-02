using Sportify.Domain.Entities;
using Sportify.Domain.Enums;

namespace Sportify.Application.Interfaces;

public interface IDashboardRepository
{
    Task<int> CountActiveUsersAsync();
    Task<int> CountActiveSportMembersAsync();
    /// <summary>Deportistas activos que no asisten a un entrenamiento desde <paramref name="desde"/>, en hora de Colombia.</summary>
    Task<int> CountActiveMembersWithoutAttendanceSinceAsync(DateTime desde);
    /// <summary>Membresías de los deportistas activos, con su plan.</summary>
    Task<IReadOnlyList<Membresia>> GetActiveMembersMembershipsAsync();
    /// <summary>Liquidaciones mensuales de los deportistas activos.</summary>
    Task<IReadOnlyList<LiquidacionMensual>> GetActiveMembersSettlementsAsync();
    Task<int> CountPaymentsByStatusAsync(EstadoPago estado);
    Task<decimal> SumApprovedPaymentsSinceAsync(DateTime desde, DateTime? hastaExclusivo = null);
    Task<decimal> SumAllApprovedPaymentsAsync();
    Task<int> CountScheduledTrainingsAsync(DateTime desde);
    Task<int> CountActiveCompetitionsAsync(DateTime desde);
    Task<(int PresentCount, int TotalCount)> GetAttendanceTotalsAsync();
    Task<IReadOnlyList<(int Year, int Month, decimal TotalCOP)>> GetMonthlyApprovedPaymentsSinceAsync(
        DateTime desde,
        DateTime? hastaExclusivo = null);
    Task<IReadOnlyList<(int Year, int Month, int Count)>> GetMonthlyNewUsersSinceAsync(DateTime desde);
    Task<IReadOnlyList<(EstadoMembresia Estado, int Count)>> GetMembershipsGroupedByStatusAsync();
}
