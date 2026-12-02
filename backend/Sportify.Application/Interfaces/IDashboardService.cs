using Sportify.Application.DTOs.Dashboard;

namespace Sportify.Application.Interfaces;

public interface IDashboardService
{
    Task<DashboardStatsDto> GetStatsAsync();
    Task<DashboardAlertsDetailDto> GetAlertsDetailAsync(string? tipo = null);
    Task<DashboardLiveMetricsDto> GetLiveMetricsAsync(DateOnly? startDate = null, DateOnly? endDate = null);
}
