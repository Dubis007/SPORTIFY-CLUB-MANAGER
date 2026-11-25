using Sportify.Domain.Time;

namespace Sportify.Domain.Rules;

/// <summary>Límites de las fechas de sesiones, competencias y membresías: fuera de ellos es un año mal escrito.</summary>
public static class ClubDateRules
{
    public static readonly DateTime MinDate = new(2020, 1, 1);

    /// <summary>Hasta cuántos años hacia adelante se programa.</summary>
    public const int MaxYearsAhead = 2;

    public static void EnsureInRange(DateTime fecha, string nombre)
    {
        var limite = ColombiaClock.Today.AddYears(MaxYearsAhead);
        if (fecha.Date < MinDate || fecha.Date > limite)
            throw new ArgumentException($"{nombre} debe estar entre {MinDate:dd/MM/yyyy} y {limite:dd/MM/yyyy}.");
    }

    /// <summary>Antes se aceptaba un fin anterior al inicio, o ninguno de los dos.</summary>
    public static void EnsureSchedule(DateTime inicio, DateTime fin)
    {
        EnsureInRange(inicio, "La fecha de inicio");
        EnsureInRange(fin, "La fecha de fin");
        if (fin <= inicio)
            throw new ArgumentException("La fecha y hora de fin debe ser posterior a la de inicio.");
    }
}
