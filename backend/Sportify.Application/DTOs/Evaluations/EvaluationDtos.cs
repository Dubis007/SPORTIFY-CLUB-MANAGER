using System.ComponentModel.DataAnnotations;

namespace Sportify.Application.DTOs.Evaluations;

public class PresetObservationDto
{
    public int Id { get; set; }
    public string Texto { get; set; } = string.Empty;
}

public class EvaluationDto
{
    public int Id { get; set; }
    public int InscripcionId { get; set; }
    public decimal Puntaje { get; set; }
    public int? Posicion { get; set; }
    public string? Desempeno { get; set; }
    public int? ObservacionPredeterminadaId { get; set; }
    public string TipoObservacion { get; set; } = "PROPIA";
    public string? Comentarios { get; set; }
    public DateTime EvaluadoEn { get; set; }
    public int EvaluadoPorId { get; set; }
    public string UsuarioNombre { get; set; } = string.Empty;
    public string CompetenciaNombre { get; set; } = string.Empty;
}

public class EvaluationOptionDto
{
    public int Id { get; set; }
    public string UsuarioNombre { get; set; } = string.Empty;
    public string CompetenciaNombre { get; set; } = string.Empty;
    public DateTime FechaInicio { get; set; }
}

public class SaveEvaluationDto
{
    [Range(1, int.MaxValue, ErrorMessage = "La inscripción no es válida")]
    public int InscripcionId { get; set; }

    [Range(0d, 10d, ErrorMessage = "El puntaje debe estar entre 0 y 10")]
    public decimal Puntaje { get; set; }

    [Range(1, 1000, ErrorMessage = "La posición debe estar entre 1 y 1000")]
    public int? Posicion { get; set; }

    [MaxLength(50, ErrorMessage = "El nivel de desempeño no puede superar los 50 caracteres")]
    public string? Desempeno { get; set; }

    /// <summary>Opción 1 de 2 (excluyente): ID (1..10) del catálogo de observaciones predeterminadas de patinaje.</summary>
    public int? ObservacionPredeterminadaId { get; set; }

    /// <summary>Opción 2 de 2 (excluyente): Observación propia redactada por el evaluador.</summary>
    [MaxLength(1000, ErrorMessage = "La observación no puede superar los 1000 caracteres")]
    public string? ObservacionPropia { get; set; }

    /// <summary>Alias compatible para observación propia.</summary>
    [MaxLength(1000, ErrorMessage = "La observación no puede superar los 1000 caracteres")]
    public string? Comentarios { get; set; }
}
