namespace Sportify.Application.Exceptions;

/// <summary>
/// Se lanza cuando el club al que pertenece el usuario está suspendido temporalmente o inactivo.
/// Se traduce en una respuesta HTTP 403 ProblemDetails con código <c>CLUB_SUSPENDED</c>.
/// </summary>
public sealed class ClubSuspendedException : Exception
{
    public const string ErrorCode = "CLUB_SUSPENDED";

    public string ClubNombre { get; }

    public ClubSuspendedException(string clubNombre, string? motivo = null)
        : base(BuildMessage(clubNombre, motivo))
    {
        ClubNombre = clubNombre;
    }

    public static string BuildMessage(string clubNombre, string? motivo = null)
    {
        var baseMsg = $"El servicio del club '{clubNombre}' se encuentra suspendido temporalmente por estado de licencia.";
        if (!string.IsNullOrWhiteSpace(motivo))
            return $"{baseMsg} Motivo: {motivo.Trim()}. Contacta a la administración general de Sportify.";
        return $"{baseMsg} Contacta a la administración general de Sportify.";
    }
}
