namespace Sportify.Application.DTOs.Users;

/// <summary>DTO con el cálculo del próximo cumpleaños de un integrante activo del club en horario Colombia (UTC-5).</summary>
public class UpcomingBirthdayDto
{
    public int UsuarioId { get; set; }
    public string NombreCompleto { get; set; } = string.Empty;
    public string Rol { get; set; } = string.Empty;
    public int Mes { get; set; }
    public int Dia { get; set; }
    public DateTime ProximaFecha { get; set; }
    public int DiasFaltantes { get; set; }
    public bool EsHoy => DiasFaltantes == 0;
    public bool AlertaCalendario7Dias => DiasFaltantes is >= 0 and <= 7;
    public string ZonaHoraria { get; set; } = "America/Bogota (UTC-5)";
}
