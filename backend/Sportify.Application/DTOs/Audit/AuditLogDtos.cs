using Sportify.Application.DTOs.Common;

namespace Sportify.Application.DTOs.Audit;

public class AuditLogDto
{
    public int Id { get; set; }
    public int? ClubId { get; set; }
    public int? UsuarioId { get; set; }
    public string UsuarioNombre { get; set; } = string.Empty;
    public string UsuarioCorreo { get; set; } = string.Empty;
    public string Rol { get; set; } = string.Empty;
    public string Accion { get; set; } = string.Empty;
    public string Entidad { get; set; } = string.Empty;
    public string? EntidadId { get; set; }
    public string MetodoHttp { get; set; } = string.Empty;
    public string Ruta { get; set; } = string.Empty;
    public int CodigoEstado { get; set; }
    public string Detalle { get; set; } = string.Empty;
    public string? IpAddress { get; set; }
    public DateTime FechaHoraColombia { get; set; }
}

public class AuditLogFilterDto : PaginationParams
{
    public int? ClubId { get; set; }
    public string? Rol { get; set; }
    public int? UsuarioId { get; set; }
    public string? Accion { get; set; }
    public string? Entidad { get; set; }
    public DateOnly? Desde { get; set; }
    public DateOnly? Hasta { get; set; }
}

public class CreateAuditLogDto
{
    public int? ClubId { get; set; }
    public int? UsuarioId { get; set; }
    public string UsuarioNombre { get; set; } = string.Empty;
    public string UsuarioCorreo { get; set; } = string.Empty;
    public string Rol { get; set; } = "ANONIMO";
    public string Accion { get; set; } = string.Empty;
    public string Entidad { get; set; } = string.Empty;
    public string? EntidadId { get; set; }
    public string MetodoHttp { get; set; } = string.Empty;
    public string Ruta { get; set; } = string.Empty;
    public int CodigoEstado { get; set; } = 200;
    public string Detalle { get; set; } = string.Empty;
    public string? IpAddress { get; set; }
}
