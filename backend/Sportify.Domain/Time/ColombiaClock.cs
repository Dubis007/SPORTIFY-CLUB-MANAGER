namespace Sportify.Domain.Time;

/// <summary>
/// Reloj oficial de Sportify estandarizado a la zona horaria de Colombia (America/Bogota, UTC-5 permanente).
/// </summary>
public static class ColombiaClock
{
    public const string TimeZoneId = "America/Bogota";
    public static readonly TimeSpan UtcOffset = TimeSpan.FromHours(-5);

    public static readonly TimeZoneInfo TimeZone = TimeZoneInfo.CreateCustomTimeZone(
        id: TimeZoneId,
        baseUtcOffset: UtcOffset,
        displayName: "(UTC-05:00) Bogotá, Lima, Quito",
        standardDisplayName: "Hora oficial de Colombia (COT)");

    /// <summary>Fecha y hora actual en Colombia (UTC-5).</summary>
    public static DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZone);

    /// <summary>Fecha actual (00:00:00) en Colombia (UTC-5).</summary>
    public static DateTime Today => Now.Date;

    /// <summary>Fecha y hora actual con desplazamiento explícito -05:00.</summary>
    public static DateTimeOffset NowOffset => new(Now, UtcOffset);

    /// <summary>Convierte cualquier marca de tiempo a hora oficial de Colombia (UTC-5).</summary>
    public static DateTime ToColombiaTime(DateTime dateTime)
    {
        return dateTime.Kind switch
        {
            DateTimeKind.Utc => TimeZoneInfo.ConvertTimeFromUtc(dateTime, TimeZone),
            DateTimeKind.Local => TimeZoneInfo.ConvertTimeFromUtc(dateTime.ToUniversalTime(), TimeZone),
            _ => dateTime
        };
    }

    /// <summary>Convierte una marca de tiempo asumida en UTC a hora oficial de Colombia (UTC-5).</summary>
    public static DateTime FromUtc(DateTime utcDateTime)
    {
        var normalizedUtc = DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeFromUtc(normalizedUtc, TimeZone);
    }

    /// <summary>Indica si la fecha en Colombia está dentro de los primeros 15 días del mes (ventana de pago oportuno).</summary>
    public static bool IsWithinMonthlyPaymentWindow(DateTime? colombiaDate = null)
    {
        var date = (colombiaDate ?? Today).Date;
        return date.Day is >= 1 and <= 15;
    }

    /// <summary>Indica si la fecha en Colombia está en la ventana de alerta temprana (días 8 al 15, 1 semana antes del límite).</summary>
    public static bool IsWithinEarlyPaymentAlertWindow(DateTime? colombiaDate = null)
    {
        var date = (colombiaDate ?? Today).Date;
        return date.Day is >= 8 and <= 15;
    }

    /// <summary>Indica si ya superó el día 15 del mes en Colombia (a partir del día 16 entra en mora si no ha pagado).</summary>
    public static bool IsPastMonthlyPaymentCutoff(DateTime? colombiaDate = null)
    {
        var date = (colombiaDate ?? Today).Date;
        return date.Day >= 16;
    }
}
