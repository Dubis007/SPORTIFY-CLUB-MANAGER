using Sportify.Application.DTOs.Audit;
using Sportify.Application.DTOs.Common;

namespace Sportify.Application.Interfaces;

public interface IAuditLogService
{
    Task RecordAsync(CreateAuditLogDto dto);
    Task<PagedResult<AuditLogDto>> GetPagedAsync(AuditLogFilterDto filter);
}
