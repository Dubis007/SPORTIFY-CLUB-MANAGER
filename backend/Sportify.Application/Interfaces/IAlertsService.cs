using Sportify.Application.DTOs.Alerts;

namespace Sportify.Application.Interfaces;

public interface IAlertsService
{
    Task<AlertsPanelResponseDto> GetAlertsPanelAsync(
        int requesterUserId,
        string requesterRole,
        DateTime? referenceColombiaDate = null);
}
