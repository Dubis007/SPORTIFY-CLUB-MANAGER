using Sportify.Domain.Enums;
using Sportify.Domain.Time;

namespace Sportify.Domain.Entities;

public class InscripcionCompetencia
{
    public int Id { get; set; }
    public int CompetenciaId { get; set; }
    public int UsuarioId { get; set; }
    public EstadoInscripcion Estado { get; set; } = EstadoInscripcion.PENDIENTE;
    public DateTime FechaInscripcion { get; set; } = ColombiaClock.Now;

    // Navigation properties
    public virtual Competencia Competencia { get; set; } = null!;
    public virtual Usuario Usuario { get; set; } = null!;
    public virtual EvaluacionCompetencia? Evaluacion { get; set; }
}
