namespace Sportify.Domain.Entities;

/// <summary>
/// Acción que propone el asesor de retención (agente deliberativo).
/// No se ejecuta hasta que un administrador la aprueba (semiautomático).
/// </summary>
public class PropuestaAgente
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public int? MembresiaId { get; set; }
    public string Accion { get; set; } = string.Empty;      // CONTACTAR | EXTENDER_GRACIA_7_DIAS | OFRECER_CAMBIO_PLAN
    public string Prioridad { get; set; } = string.Empty;   // ALTA | MEDIA | BAJA
    public string Justificacion { get; set; } = string.Empty;
    public string Modo { get; set; } = string.Empty;        // llm | simulado
    public string Estado { get; set; } = "PENDIENTE_APROBACION"; // PENDIENTE_APROBACION | APROBADA | RECHAZADA
    public int? DecididoPorId { get; set; }
    public DateTime? DecididoEn { get; set; }
    public DateTime CreadoEn { get; set; } = DateTime.UtcNow;

    public virtual Usuario Usuario { get; set; } = null!;
}
