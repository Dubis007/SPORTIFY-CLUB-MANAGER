namespace Sportify.Application.Interfaces;

/// <summary>
/// Contexto de Row Level Security (RLS) para aislamiento multi-tenant (Sede/Club) y por titularidad de usuario.
/// </summary>
public interface ITenantRlsContext
{
    int? CurrentClubId { get; }
    int? CurrentTenantId { get; }
    int? CurrentUserId { get; }
    string? CurrentUserRole { get; }
    bool IsRlsEnabled { get; }
    bool IsMemberScoped { get; }
    bool IsSuperAdmin { get; }

    void EnableRls(int? tenantId, int? userId = null, string? role = null, int? clubId = null);
    void DisableRls();
}
