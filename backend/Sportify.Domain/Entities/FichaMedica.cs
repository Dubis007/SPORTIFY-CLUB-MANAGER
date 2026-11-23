using Sportify.Domain.Time;

namespace Sportify.Domain.Entities;

/// <summary>
/// Ficha médica confidencial de un miembro deportista con datos sensibles cifrados (AES-256-GCM) y hasta 2 acudientes.
/// </summary>
public class FichaMedica
{
    public int Id { get; set; }
    public int UsuarioId { get; set; }
    public string Apellidos { get; set; } = string.Empty;
    public string TipoDocumento { get; set; } = "CC"; // CC o TI
    public string Identificacion { get; set; } = string.Empty; // Cifrado AES-256-GCM
    public string TipoSangre { get; set; } = string.Empty; // Cifrado AES-256-GCM
    public string Eps { get; set; } = string.Empty; // Cifrado AES-256-GCM
    public string? PolizaSeguro { get; set; } // Cifrado AES-256-GCM (opcional)
    public DateTime CreadoEn { get; set; } = ColombiaClock.Now;
    public DateTime ActualizadoEn { get; set; } = ColombiaClock.Now;

    public virtual Usuario Usuario { get; set; } = null!;
    public virtual ICollection<Acudiente> Acudientes { get; set; } = new List<Acudiente>();
}
