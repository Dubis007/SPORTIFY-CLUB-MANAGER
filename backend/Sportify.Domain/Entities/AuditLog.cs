using Sportify.Domain.Time;

namespace Sportify.Domain.Entities;

/// <summary>
/// Registro inmutable en el Log Global de Auditoría de acciones por rol y accesos sensibles (UTC-5 Colombia).
/// </summary>
public class AuditLog
{
    public int Id { get; set; }
    public int? ClubId { get; set; }
    public int? UsuarioId { get; set; }
    public string UsuarioNombre { get; set; } = string.Empty;
    public string UsuarioCorreo { get; set; } = string.Empty;
    public string Rol { get; set; } = "ANONIMO";
    public string Accion { get; set; } = string.Empty; // CREATE, UPDATE, DELETE, HARD_DELETE, SENSITIVE_READ, LOGIN, APPROVE, REJECT
    public string Entidad { get; set; } = string.Empty;
    public string? EntidadId { get; set; }
    public string MetodoHttp { get; set; } = string.Empty;
    public string Ruta { get; set; } = string.Empty;
    public int CodigoEstado { get; set; }
    public string Detalle { get; set; } = string.Empty;
    public string? IpAddress { get; set; }
    public DateTime FechaHoraColombia { get; set; } = ColombiaClock.Now;
}
