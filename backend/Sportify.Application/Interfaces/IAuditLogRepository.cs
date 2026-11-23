using Sportify.Application.DTOs.Audit;
using Sportify.Domain.Entities;

namespace Sportify.Application.Interfaces;

public interface IAuditLogRepository
{
    Task AddAsync(AuditLog log);
    Task<(IReadOnlyList<AuditLog> Items, int Total)> GetPagedAsync(AuditLogFilterDto filter);
}
