using Sportify.Application.DTOs.Audit;
using Sportify.Application.DTOs.Common;
using Sportify.Application.Interfaces;
using Sportify.Domain.Entities;
using Sportify.Domain.Time;

namespace Sportify.Application.Services;

public class AuditLogService : IAuditLogService
{
    private readonly IAuditLogRepository _repository;

    public AuditLogService(IAuditLogRepository repository)
    {
        _repository = repository;
    }

    public async Task RecordAsync(CreateAuditLogDto dto)
    {
        var entity = new AuditLog
        {
            ClubId = dto.ClubId,
            UsuarioId = dto.UsuarioId,
            UsuarioNombre = dto.UsuarioNombre ?? string.Empty,
            UsuarioCorreo = dto.UsuarioCorreo ?? string.Empty,
            Rol = string.IsNullOrWhiteSpace(dto.Rol) ? "ANONIMO" : dto.Rol.ToUpperInvariant(),
            Accion = string.IsNullOrWhiteSpace(dto.Accion) ? "ACTION" : dto.Accion.ToUpperInvariant(),
            Entidad = dto.Entidad ?? string.Empty,
            EntidadId = dto.EntidadId,
            MetodoHttp = dto.MetodoHttp ?? string.Empty,
            Ruta = dto.Ruta ?? string.Empty,
            CodigoEstado = dto.CodigoEstado,
            Detalle = dto.Detalle ?? string.Empty,
            IpAddress = dto.IpAddress,
            FechaHoraColombia = ColombiaClock.Now
        };

        await _repository.AddAsync(entity);
    }

    public async Task<PagedResult<AuditLogDto>> GetPagedAsync(AuditLogFilterDto filter)
    {
        var (items, total) = await _repository.GetPagedAsync(filter);

        return new PagedResult<AuditLogDto>
        {
            Items = items.Select(MapToDto).ToList(),
            Page = filter.Page,
            PageSize = filter.PageSize,
            TotalCount = total
        };
    }

    private static AuditLogDto MapToDto(AuditLog log) => new()
    {
        Id = log.Id,
        ClubId = log.ClubId,
        UsuarioId = log.UsuarioId,
        UsuarioNombre = log.UsuarioNombre,
        UsuarioCorreo = log.UsuarioCorreo,
        Rol = log.Rol,
        Accion = log.Accion,
        Entidad = log.Entidad,
        EntidadId = log.EntidadId,
        MetodoHttp = log.MetodoHttp,
        Ruta = log.Ruta,
        CodigoEstado = log.CodigoEstado,
        Detalle = log.Detalle,
        IpAddress = log.IpAddress,
        FechaHoraColombia = log.FechaHoraColombia
    };
}
