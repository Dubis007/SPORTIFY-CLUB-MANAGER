using System.ComponentModel.DataAnnotations;

namespace Sportify.Application.DTOs.Competitions;

public class CompetitionDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public DateTime FechaInicio { get; set; }
    public DateTime FechaFin { get; set; }
    public string Ubicacion { get; set; } = string.Empty;
    public decimal CostoInscripcionCOP { get; set; }
    public DateTime CreadoEn { get; set; }
}

public class SaveCompetitionDto
{
    [Required(ErrorMessage = "El nombre de la competencia es obligatorio")]
    [MaxLength(200, ErrorMessage = "El nombre no puede superar los 200 caracteres")]
    public string Nombre { get; set; } = string.Empty;

    [MaxLength(1000, ErrorMessage = "Las notas no pueden superar los 1000 caracteres")]
    public string Descripcion { get; set; } = string.Empty;

    public DateTime FechaInicio { get; set; }
    public DateTime FechaFin { get; set; }

    [Required(ErrorMessage = "El lugar es obligatorio")]
    [MaxLength(200, ErrorMessage = "El lugar no puede superar los 200 caracteres")]
    public string Ubicacion { get; set; } = string.Empty;

    [Range(0, MoneyLimits.MaxCOP, ErrorMessage = "El costo de inscripción debe estar entre $0 y $999.999.999 COP")]
    public decimal CostoInscripcionCOP { get; set; } = 50_000m;
}
