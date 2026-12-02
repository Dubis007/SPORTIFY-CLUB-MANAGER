using Sportify.Domain.Entities;
using Sportify.Domain.Enums;

namespace Sportify.Application.Interfaces;

public interface IDashboardRepository
{
    Task<int> CountActiveUsersAsync();
    Task<int> CountActiveSportMembersAsync();
    /// <summary>Deportistas activos que no asisten a un entrenamiento desde <paramref name="desde"/>, en hora de Colombia.</summary>
    Task<int> CountActiveMembersWithoutAttendanceSinceAsync(DateTime desde);
    /// <summary>Detalle de deportistas activos sin asistencia presente desde <paramref name="desde"/> y su última asistencia registrada.</summary>
    Task<IReadOnlyList<(Usuario Usuario, DateTime? UltimaAsistencia)>> GetActiveMembersWithoutAttendanceSinceAsync(DateTime desde);
    /// <summary>Membresías de los deportistas activos, con su titular y su plan.</summary>
    Task<IReadOnlyList<Membresia>> GetActiveMembersMembershipsAsync();
    /// <summary>Liquidaciones mensuales de los deportistas activos.</summary>
    Task<IReadOnlyList<LiquidacionMensual>> GetActiveMembersSettlementsAsync();
    Task<int> CountPaymentsByStatusAsync(EstadoPago estado, DateTime? desde = null, DateTime? hastaExclusivo = null);
    /// <summary>Suma de pagos en el estado indicado dentro de la ventana de fechas opcional (hora Colombia).</summary>
    Task<decimal> SumPaymentsByStatusAsync(EstadoPago estado, DateTime? desde = null, DateTime? hastaExclusivo = null);
    /// <summary>Pagos en estado PENDIENTE de conciliación con su titular y estado de comprobante.</summary>
    Task<IReadOnlyList<Pago>> GetPendingPaymentsForReviewAsync();
    Task<decimal> SumApprovedPaymentsSinceAsync(DateTime desde, DateTime? hastaExclusivo = null);
    Task<decimal> SumAllApprovedPaymentsAsync(DateTime? desde = null, DateTime? hastaExclusivo = null);
    Task<int> CountScheduledTrainingsAsync(DateTime desde);
    Task<int> CountActiveCompetitionsAsync(DateTime desde);
    Task<(int PresentCount, int TotalCount)> GetAttendanceTotalsAsync(DateTime? desde = null, DateTime? hastaExclusivo = null);
    Task<IReadOnlyList<(int Year, int Month, decimal TotalCOP)>> GetMonthlyApprovedPaymentsSinceAsync(
        DateTime desde,
        DateTime? hastaExclusivo = null);
    Task<IReadOnlyList<(int Year, int Month, int Count)>> GetMonthlyNewUsersSinceAsync(DateTime desde);
    Task<IReadOnlyList<(EstadoMembresia Estado, int Count)>> GetMembershipsGroupedByStatusAsync();
}
