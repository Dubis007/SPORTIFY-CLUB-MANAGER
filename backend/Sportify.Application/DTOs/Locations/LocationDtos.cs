using System.ComponentModel.DataAnnotations;
using Sportify.Domain.Rules;

namespace Sportify.Application.DTOs.Locations;

public class LocationDto
{
    public int Id { get; set; }
    public int ClubId { get; set; } = 1;
    public string? CodigoOficial { get; set; }
    public string? Nombre { get; set; }
    public string? Direccion { get; set; }
    public string? Ciudad { get; set; }
    public string? Telefono { get; set; }
    public bool Activo { get; set; }
    public DateTime CreadoEn { get; set; }
    public int UsuariosActivos { get; set; }
    /// <summary>Total de deportistas (rol MIEMBRO, activos e inactivos) asignados a la sede: los que se trasladarían al desactivar una sede oficial.</summary>
    public int DeportistasVinculados { get; set; }
    public int Empleados { get; set; }
    /// <summary>Usuarios de cualquier rol o estado con la sede asignada: mientras haya alguno no se puede eliminar.</summary>
    public int UsuariosVinculados { get; set; }
    /// <summary>Entrenamientos de la sede, incluidos los borrados, que la base sigue guardando.</summary>
    public int EntrenamientosVinculados { get; set; }
    public bool EsModalidadOficial =>
        SportifyCategoryRules.IsOfficialCode(CodigoOficial) ||
        (string.IsNullOrWhiteSpace(CodigoOficial) && ClubId <= 1 && SportifyCategoryRules.IsOfficialSede(Id));
    /// <summary>Cantidad de deportistas trasladados si la actualización desactivó una sede oficial.</summary>
    public int? DeportistasTrasladados { get; set; }
    public int? SedeDestinoId { get; set; }
    public string? SedeDestinoNombre { get; set; }
}

/// <summary>Resultado de activar o desactivar una sede, incluyendo el conteo de deportistas trasladados si era oficial.</summary>
public class LocationStatusResultDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public bool Activo { get; set; }
    public int DeportistasTrasladados { get; set; }
    public int? SedeDestinoId { get; set; }
    public string? SedeDestinoNombre { get; set; }
}

public class SaveLocationDto
{
    [Required(ErrorMessage = "El nombre de la sede es obligatorio")]
    [MaxLength(150, ErrorMessage = "El nombre no puede superar los 150 caracteres")]
    public string Nombre { get; set; } = string.Empty;

    // La dirección y el teléfono se guardan cifrados en 500 caracteres: unos más largos se recortaban y ya no se podían leer
    [Required(ErrorMessage = "La dirección es obligatoria")]
    [MaxLength(150, ErrorMessage = "La dirección no puede superar los 150 caracteres")]
    public string Direccion { get; set; } = string.Empty;

    [Required(ErrorMessage = "La ciudad es obligatoria")]
    [MaxLength(100, ErrorMessage = "La ciudad no puede superar los 100 caracteres")]
    public string Ciudad { get; set; } = string.Empty;

    [MaxLength(30, ErrorMessage = "El teléfono no puede superar los 30 caracteres")]
    public string? Telefono { get; set; }

    public bool Activo { get; set; } = true;
}
