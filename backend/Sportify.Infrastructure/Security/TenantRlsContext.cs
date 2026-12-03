using Sportify.Application.Interfaces;

namespace Sportify.Infrastructure.Security;

/// <summary>
/// Implementación del contexto de Row Level Security (RLS) basada en AsyncLocal para compatibilidad con DbContextPooling.
/// Soporta aislamiento simultáneo por organización (ClubId), modalidad/sede opcional (TenantId) y titularidad (MIEMBRO).
/// </summary>
public sealed class TenantRlsContext : ITenantRlsContext
{
    public sealed record RlsSnapshot(
        int? ClubId,
        int? TenantId,
        int? UserId,
        string? Role,
        bool IsEnabled)
    {
        public bool IsMemberScoped =>
            IsEnabled && string.Equals(Role, "MIEMBRO", StringComparison.OrdinalIgnoreCase);

        public bool IsSuperAdmin =>
            IsEnabled && string.Equals(Role, "SUPERADMIN", StringComparison.OrdinalIgnoreCase);
    }

    private static readonly AsyncLocal<RlsSnapshot?> CurrentSnapshot = new();

    public static RlsSnapshot? Current => CurrentSnapshot.Value;

    public int? CurrentClubId => CurrentSnapshot.Value?.ClubId;
    public int? CurrentTenantId => CurrentSnapshot.Value?.TenantId;
    public int? CurrentUserId => CurrentSnapshot.Value?.UserId;
    public string? CurrentUserRole => CurrentSnapshot.Value?.Role;
    public bool IsRlsEnabled => CurrentSnapshot.Value?.IsEnabled ?? false;
    public bool IsMemberScoped => CurrentSnapshot.Value?.IsMemberScoped ?? false;
    public bool IsSuperAdmin => CurrentSnapshot.Value?.IsSuperAdmin ?? false;

    public void EnableRls(int? tenantId, int? userId = null, string? role = null, int? clubId = null)
    {
        CurrentSnapshot.Value = new RlsSnapshot(clubId, tenantId, userId, role, IsEnabled: true);
    }

    public void DisableRls()
    {
        CurrentSnapshot.Value = null;
    }
}
