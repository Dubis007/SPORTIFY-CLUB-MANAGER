using Microsoft.EntityFrameworkCore;
using Sportify.Application.Exceptions;
using Sportify.Application.Interfaces;
using Sportify.Domain.Entities;
using Sportify.Infrastructure.Persistence;

namespace Sportify.Infrastructure.Security;

public sealed class ClubAccessEvaluator : IClubAccessEvaluator
{
    private readonly SportifyDbContext _context;

    public ClubAccessEvaluator(SportifyDbContext context)
    {
        _context = context;
    }

    public async Task<ClubAccessDecision> EvaluateAsync(
        int userId,
        int? tokenClubId,
        string? role,
        CancellationToken cancellationToken = default)
    {
        var user = await _context.Usuarios
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Include(u => u.Club)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user is null || !user.Activo)
        {
            return new ClubAccessDecision(
                ClubAccessStatus.AccountDisabled,
                user?.ClubId ?? tokenClubId,
                "La cuenta se encuentra desactivada.");
        }

        if (string.Equals(role, "SUPERADMIN", StringComparison.OrdinalIgnoreCase))
        {
            return new ClubAccessDecision(ClubAccessStatus.Allowed, null);
        }

        var clubId = user.ClubId ?? tokenClubId ?? Club.DefaultClubId;
        var club = user.Club
            ?? await _context.Clubes.AsNoTracking().FirstOrDefaultAsync(c => c.Id == clubId, cancellationToken);

        if (club is not null && !club.EstaOperativo)
        {
            return new ClubAccessDecision(
                ClubAccessStatus.ClubSuspended,
                clubId,
                ClubSuspendedException.BuildMessage(club.Nombre, club.MotivoSuspension));
        }

        return new ClubAccessDecision(ClubAccessStatus.Allowed, clubId);
    }
}
