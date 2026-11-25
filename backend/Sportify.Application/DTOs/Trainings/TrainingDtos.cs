using System.ComponentModel.DataAnnotations;
using Sportify.Domain.Enums;

namespace Sportify.Application.DTOs.Trainings;

public class TrainingDto
{
    public int Id { get; set; }
    public int SedeId { get; set; }

    /// <summary>Nombre de la modalidad/sede donde se entrena (ESCUELA o CLUB).</summary>
    public string? SedeNombre { get; set; }
    public int EntrenadorId { get; set; }

    /// <summary>Nombre completo del entrenador responsable.</summary>
    public string? EntrenadorNombre { get; set; }
    public string? Categoria { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public DateTime FechaHora { get; set; }
    public DateTime FechaFin { get; set; }
    public int CapacidadMaxima { get; set; }
    public string Estado { get; set; } = "PENDIENTE";
    public DateTime CreadoEn { get; set; }
}

public class SaveTrainingDto
{
    public int SedeId { get; set; }
    public int EntrenadorId { get; set; }

    /// <summary>Al editar: nula conserva la que tiene; vacía deja la sesión para todas.</summary>
    public string? Categoria { get; set; }

    [Required(ErrorMessage = "El título es obligatorio")]
    [MaxLength(150, ErrorMessage = "El título no puede superar los 150 caracteres")]
    public string Titulo { get; set; } = string.Empty;

    [MaxLength(1000, ErrorMessage = "Las notas no pueden superar los 1000 caracteres")]
    public string Descripcion { get; set; } = string.Empty;

    public DateTime FechaHora { get; set; }
    public DateTime FechaFin { get; set; }

    /// <summary>0 deja el cupo por defecto al crear y el que tenía al editar.</summary>
    [Range(0, 500, ErrorMessage = "El cupo debe estar entre 1 y 500 deportistas")]
    public int CapacidadMaxima { get; set; }

    public string Estado { get; set; } = "PENDIENTE";
}

/// <summary>Opción de un selector del formulario de entrenamientos: solo el identificador y el nombre visible.</summary>
public class TrainingOptionDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
}

/// <summary>Sedes/modalidades, entrenadores y categorías disponibles al programar o editar una sesión.</summary>
public class TrainingFormOptionsDto
{
    public List<TrainingOptionDto> Sedes { get; set; } = new();
    public List<TrainingOptionDto> Entrenadores { get; set; } = new();
    public List<string> Categorias { get; set; } = new();
}

public class TrainingAttendanceMemberDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Apellido { get; set; } = string.Empty;
    public string Modalidad { get; set; } = "ESCUELA";
    public string? Categoria { get; set; }
    public int? Edad { get; set; }
    public bool Asistio { get; set; }
    public string? Estado { get; set; }
    public string? Observaciones { get; set; }
}

public class MarkAttendanceDto
{
    public int UsuarioId { get; set; }
    [EnumDataType(typeof(EstadoAsistencia), ErrorMessage = "El estado de asistencia no es válido")]
    public EstadoAsistencia Estado { get; set; } = EstadoAsistencia.PRESENTE;

    // Se guarda cifrada en 1000 caracteres: una más larga se recortaba y ya no se podía leer
    [MaxLength(300, ErrorMessage = "El comentario no puede superar los 300 caracteres")]
    public string? Observaciones { get; set; }
}

public class MemberAttendanceSessionDetailDto
{
    public int EntrenamientoId { get; set; }
    public string Titulo { get; set; } = string.Empty;
    public string? CategoriaEntrenamiento { get; set; }
    public DateTime FechaHora { get; set; }
    public string Estado { get; set; } = string.Empty;
    public bool CuentaParaCobro { get; set; }
    public string? Observaciones { get; set; }
}

public class MemberMonthlyAttendanceSummaryDto
{
    public int UsuarioId { get; set; }
    public string NombreCompleto { get; set; } = string.Empty;
    public string TipoDocumento { get; set; } = "CC";
    public string NumeroDocumento { get; set; } = string.Empty;
    public string Modalidad { get; set; } = "ESCUELA";
    public string? Categoria { get; set; }
    public int? Edad { get; set; }
    public int Anio { get; set; }
    public int Mes { get; set; }
    public int TotalAsistenciasEfectivas { get; set; } // PRESENTE + TARDE
    public int TotalPresente { get; set; }
    public int TotalTarde { get; set; }
    public int TotalAusente { get; set; }
    public int TotalExcusa { get; set; }
    public List<MemberAttendanceSessionDetailDto> Sesiones { get; set; } = new();
}
