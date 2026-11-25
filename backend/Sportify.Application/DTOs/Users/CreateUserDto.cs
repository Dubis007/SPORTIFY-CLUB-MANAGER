using System.ComponentModel.DataAnnotations;

namespace Sportify.Application.DTOs.Users;

/// <summary>DTO para la creación de un nuevo usuario en el sistema.</summary>
public class CreateUserDto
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

    [Required(ErrorMessage = "La contraseña es requerida")]
    [StringLength(PasswordLimits.Max, MinimumLength = PasswordLimits.Min, ErrorMessage = PasswordLimits.Message)]
    public string Contrasena { get; set; } = string.Empty;

    /// <summary>Nombre del rol a asignar. Ej: "ADMIN", "MIEMBRO".</summary>
    [Required(ErrorMessage = "El rol es requerido")]
    public string RolNombre { get; set; } = string.Empty;

    /// <summary>Tipo de documento permitido exclusivamente: "CC" o "TI".</summary>
    public string TipoDocumento { get; set; } = "CC";

    /// <summary>Número de documento de identidad (si se omite en migración se asigna provisional).</summary>
    public string? NumeroDocumento { get; set; }

    /// <summary>1 = ESCUELA, 2 = CLUB.</summary>
    public int? SedeId { get; set; }

    /// <summary>Categoría deportiva dentro de ESCUELA o CLUB.</summary>
    public string? Categoria { get; set; }

    // Una cuenta nueva sigue el claro u oscuro de su dispositivo hasta que elija uno
    public string PreferenciaTema { get; set; } = "system"; // light | dark | system

    public DateTime? FechaNacimiento { get; set; }
}
