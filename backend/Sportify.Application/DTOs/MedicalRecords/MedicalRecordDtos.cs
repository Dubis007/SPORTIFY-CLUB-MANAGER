using System.ComponentModel.DataAnnotations;

namespace Sportify.Application.DTOs.MedicalRecords;

public class GuardianDto
{
    public int Orden { get; set; } = 1;

    [Required(ErrorMessage = "Los nombres del acudiente son obligatorios")]
    [MaxLength(100, ErrorMessage = "Los nombres no pueden superar los 100 caracteres")]
    public string Nombres { get; set; } = string.Empty;

    [Required(ErrorMessage = "Los apellidos del acudiente son obligatorios")]
    [MaxLength(100, ErrorMessage = "Los apellidos no pueden superar los 100 caracteres")]
    public string Apellidos { get; set; } = string.Empty;

    [Required(ErrorMessage = "El teléfono del acudiente es obligatorio")]
    [MaxLength(50, ErrorMessage = "El teléfono no puede superar los 50 caracteres")]
    public string Telefono { get; set; } = string.Empty;

    [Required(ErrorMessage = "El tipo de documento del acudiente es obligatorio (CC o TI)")]
    public string TipoDocumento { get; set; } = "CC";

    [Required(ErrorMessage = "La identificación del acudiente es obligatoria")]
    [MaxLength(50, ErrorMessage = "La identificación no puede superar los 50 caracteres")]
    public string Identificacion { get; set; } = string.Empty;

    [Required(ErrorMessage = "El tipo de sangre del acudiente es obligatorio")]
    [MaxLength(10, ErrorMessage = "El tipo de sangre no puede superar los 10 caracteres")]
    public string TipoSangre { get; set; } = string.Empty;
}

public class SaveMedicalRecordDto
{
    [Required(ErrorMessage = "Los apellidos son obligatorios")]
    [MaxLength(100, ErrorMessage = "Los apellidos no pueden superar los 100 caracteres")]
    public string Apellidos { get; set; } = string.Empty;

    [Required(ErrorMessage = "El tipo de documento es obligatorio (CC o TI)")]
    public string TipoDocumento { get; set; } = "CC";

    [Required(ErrorMessage = "La identificación es obligatoria")]
    [MaxLength(50, ErrorMessage = "La identificación no puede superar los 50 caracteres")]
    public string Identificacion { get; set; } = string.Empty;

    [Required(ErrorMessage = "El tipo de sangre es obligatorio")]
    [MaxLength(10, ErrorMessage = "El tipo de sangre no puede superar los 10 caracteres")]
    public string TipoSangre { get; set; } = string.Empty;

    [Required(ErrorMessage = "La EPS es obligatoria")]
    [MaxLength(150, ErrorMessage = "La EPS no puede superar los 150 caracteres")]
    public string Eps { get; set; } = string.Empty;

    [MaxLength(150, ErrorMessage = "La póliza no puede superar los 150 caracteres")]
    public string? PolizaSeguro { get; set; }

    [Required(ErrorMessage = "Debe registrar al menos 1 acudiente (máximo 2)")]
    public List<GuardianDto> Acudientes { get; set; } = new();
}

public class MedicalRecordDto
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public string NombresMiembro { get; set; } = string.Empty;
    public string Apellidos { get; set; } = string.Empty;
    public string TipoDocumento { get; set; } = "CC";
    public string Identificacion { get; set; } = string.Empty;
    public string TipoSangre { get; set; } = string.Empty;
    public string Eps { get; set; } = string.Empty;
    public string? PolizaSeguro { get; set; }
    public List<GuardianDto> Acudientes { get; set; } = new();
    public DateTime ActualizadoEn { get; set; }
}
