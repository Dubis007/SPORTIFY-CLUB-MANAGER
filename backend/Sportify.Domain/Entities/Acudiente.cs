namespace Sportify.Domain.Entities;

/// <summary>
/// Acudiente responsable asociado a la ficha médica de un miembro (mínimo 1, máximo 2 por deportista).
/// </summary>
public class Acudiente
{
    public int Id { get; set; }
    public int FichaMedicaId { get; set; }
    public int Orden { get; set; } = 1; // 1 o 2
    public string Nombres { get; set; } = string.Empty;
    public string Apellidos { get; set; } = string.Empty;
    public string Telefono { get; set; } = string.Empty; // Cifrado AES-256-GCM
    public string TipoDocumento { get; set; } = "CC"; // CC o TI
    public string Identificacion { get; set; } = string.Empty; // Cifrado AES-256-GCM
    public string TipoSangre { get; set; } = string.Empty; // Cifrado AES-256-GCM

    public virtual FichaMedica FichaMedica { get; set; } = null!;
}
