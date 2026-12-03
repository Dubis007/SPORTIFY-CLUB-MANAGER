using Sportify.Domain.Time;

namespace Sportify.Domain.Entities;

public class Usuario
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public string Apellido { get; set; } = string.Empty;
    public string Correo { get; set; } = string.Empty;
    public string ContrasenaHash { get; set; } = string.Empty;
    public string TipoDocumento { get; set; } = "CC"; // CC o TI
    public string NumeroDocumento { get; set; } = string.Empty;
    public bool RequiereActualizarDocumento { get; set; } = false;
    public string? Categoria { get; set; } // ESCUELA: PRINCIPIANTE, INTERMEDIO, AVANZADO | CLUB: PRECLUB, MENORES, TRANSICION, PREJUVENIL, JUVENIL, MAYORES
    public bool CategoriaAsignadaManualmente { get; set; } = false;
    public string PreferenciaTema { get; set; } = "system"; // light | dark | system (sigue al dispositivo)
    public bool AutorizadoEntrenarEnMora { get; set; } = false;
    public string? FotoCarnetRuta { get; set; }
    public string? CarnetQrToken { get; set; }
    public string? CarnetQrHuella { get; set; } // Datos del carnet con los que se generó el token
    public bool Activo { get; set; } = true;
    public bool SolicitaCambioClave { get; set; } = false;
    public int IntentosFallidos { get; set; } = 0;
    public DateTime? BloqueadoHasta { get; set; }
    public int? ClubId { get; set; } = Club.DefaultClubId;
    public int? SedeId { get; set; }
    public DateTime? FechaNacimiento { get; set; }
    public DateTime CreadoEn { get; set; } = ColombiaClock.Now;
    public DateTime ActualizadoEn { get; set; } = ColombiaClock.Now;

    // Navigation properties
    public virtual Club? Club { get; set; }
    public virtual Sede? Sede { get; set; }
    public virtual ICollection<UsuarioRol> UsuarioRoles { get; set; } = new List<UsuarioRol>();
    public virtual ICollection<Membresia> Membresias { get; set; } = new List<Membresia>();
    public virtual ICollection<Pago> Pagos { get; set; } = new List<Pago>();
    public virtual ICollection<Asistencia> Asistencias { get; set; } = new List<Asistencia>();
    public virtual ICollection<PasswordResetToken> PasswordResetTokens { get; set; } = new List<PasswordResetToken>();
}
