namespace Sportify.Application.Interfaces;

public enum ClubAccessStatus
{
    Allowed,
    AccountDisabled,
    ClubSuspended
}

public sealed record ClubAccessDecision(
    ClubAccessStatus Status,
    int? ClubId,
    string? Message = null);

/// <summary>
/// Evalúa en tiempo real si la cuenta autenticada y su club siguen activos para permitir o cortar en cascada el acceso.
/// </summary>
public interface IClubAccessEvaluator
{
    Task<ClubAccessDecision> EvaluateAsync(
        int userId,
        int? tokenClubId,
        string? role,
        CancellationToken cancellationToken = default);
}
