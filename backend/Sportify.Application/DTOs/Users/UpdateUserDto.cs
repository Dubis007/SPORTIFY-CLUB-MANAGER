using System.ComponentModel.DataAnnotations;

namespace Sportify.Application.DTOs.Users;

/// <summary>DTO para actualizar la información básica de un usuario.</summary>
public class UpdateUserDto
{
    [Required(ErrorMessage = "El nombre es requerido")]
    [MaxLength(100, ErrorMessage = "El nombre no puede superar los 100 caracteres")]
    public string Nombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "El apellido es requerido")]
    [MaxLength(100, ErrorMessage = "El apellido no puede superar los 100 caracteres")]
    public string Apellido { get; set; } = string.Empty;

    [Required(ErrorMessage = "El correo es requerido")]
    [EmailAddress(ErrorMessage = "El correo no es válido")]
    [MaxLength(256, ErrorMessage = "El correo no puede superar los 256 caracteres")]
    public string Correo { get; set; } = string.Empty;

    public string? TipoDocumento { get; set; }

    public string? NumeroDocumento { get; set; }

    public string? RolNombre { get; set; }

    public int? SedeId { get; set; }

    /// <summary>Nula conserva la que tiene; vacía la deja automática (por edad en CLUB, PRINCIPIANTE en ESCUELA).</summary>
    public string? Categoria { get; set; }

    public string? PreferenciaTema { get; set; }

    public DateTime? FechaNacimiento { get; set; }
}
