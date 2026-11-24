namespace Sportify.Application.DTOs.Users;

/// <summary>DTO de respuesta con la información pública de un usuario (sin datos sensibles).</summary>
public class UserDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Apellido { get; set; } = string.Empty;
    public string Correo { get; set; } = string.Empty;
    public string TipoDocumento { get; set; } = "CC";
    public string NumeroDocumento { get; set; } = string.Empty;
    public bool RequiereActualizarDocumento { get; set; }
    public List<string> Roles { get; set; } = new();
    public bool Activo { get; set; }
    public bool SolicitaCambioClave { get; set; }
    public int? SedeId { get; set; }
    public string? SedeNombre { get; set; }
    public string Modalidad { get; set; } = "ESCUELA"; // ESCUELA | CLUB
    public string? Categoria { get; set; }
    public bool CategoriaAsignadaManualmente { get; set; }
    public int? Edad { get; set; }
    public string PreferenciaTema { get; set; } = "system"; // light | dark | system
    public bool AutorizadoEntrenarEnMora { get; set; }
    public bool TieneFotoCarnet { get; set; }
    public DateTime? FechaNacimiento { get; set; }
    public DateTime CreadoEn { get; set; }
}

public class PromoteToClubDto
{
    public string? CategoriaClub { get; set; }
}

public class AssignCategoryDto
{
    public string Categoria { get; set; } = string.Empty;
    public int? SedeId { get; set; }
}
