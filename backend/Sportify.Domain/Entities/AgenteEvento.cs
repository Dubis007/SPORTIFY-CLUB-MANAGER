namespace Sportify.Domain.Entities;

/// <summary>
/// Registro de lo que hace un agente inteligente: eventos del vigilante reactivo
/// (cambios de estado, alertas) y pasos de la traza del asesor deliberativo.
/// </summary>
public class AgenteEvento
{
    public int Id { get; set; }
    public string Agente { get; set; } = string.Empty;   // VIGILANTE_MEMBRESIAS | ASESOR_RETENCION
    public string Tipo { get; set; } = string.Empty;     // MEMBRESIA_VENCIDA, POR_VENCER, PAGO_ESTANCADO, ANALISIS...
    public string Entidad { get; set; } = string.Empty;  // Membresia, Pago, Analisis
    public int? EntidadId { get; set; }
    public string Mensaje { get; set; } = string.Empty;
    public DateTime CreadoEn { get; set; } = DateTime.UtcNow;
}
