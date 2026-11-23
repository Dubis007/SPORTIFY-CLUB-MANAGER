using Sportify.Domain.Time;

namespace Sportify.Domain.Rules;

/// <summary>
/// Reglas oficiales de modalidades (ESCUELA y CLUB), categorías deportivas por edad y tipos de documento (CC, TI).
/// </summary>
public static class SportifyCategoryRules
{
    public const int EscuelaSedeId = 1;
    public const int ClubSedeId = 2;

    public const string ModalidadEscuela = "ESCUELA";
    public const string ModalidadClub = "CLUB";

    public static readonly IReadOnlyList<string> AllowedDocumentTypes = ["CC", "TI"];

    public static readonly IReadOnlyList<string> EscuelaCategories =
    [
        "PRINCIPIANTE",
        "INTERMEDIO",
        "AVANZADO"
    ];

    public static readonly IReadOnlyList<string> ClubCategories =
    [
        "PRECLUB",
        "MENORES",
        "TRANSICION",
        "PREJUVENIL",
        "JUVENIL",
        "MAYORES"
    ];

    public static readonly IReadOnlyList<string> AllCategories =
    [
        ..EscuelaCategories,
        ..ClubCategories
    ];

    public static string ValidateDocumentType(string? tipoDocumento)
    {
        if (string.IsNullOrWhiteSpace(tipoDocumento))
            return "CC";

        var normalized = tipoDocumento.Trim().ToUpperInvariant();
        if (!AllowedDocumentTypes.Contains(normalized))
        {
            throw new ArgumentException(
                $"El tipo de documento '{tipoDocumento}' no está permitido. Solo se admiten: CC, TI.");
        }

        return normalized;
    }

    public static (string NumeroDocumento, bool EsProvisional) NormalizeOrGenerateProvisionalDocument(
        string? numeroDocumento,
        int? seedId = null)
    {
        if (string.IsNullOrWhiteSpace(numeroDocumento))
        {
            var suffix = seedId.HasValue
                ? seedId.Value.ToString("D6")
                : Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
            return ($"PROV-{suffix}", true);
        }

        var trimmed = numeroDocumento.Trim();
        var isProvisional = trimmed.StartsWith("PROV-", StringComparison.OrdinalIgnoreCase);
        return (trimmed, isProvisional);
    }

    public static int? CalculateAge(DateTime? birthDate, DateTime? referenceDate = null)
    {
        if (!birthDate.HasValue)
            return null;

        var today = (referenceDate ?? ColombiaClock.Today).Date;
        var dob = birthDate.Value.Date;
        var age = today.Year - dob.Year;
        if (dob > today.AddYears(-age))
        {
            age--;
        }

        return Math.Max(0, age);
    }

    /// <summary>
    /// Calcula la categoría oficial de CLUB según la edad del deportista:
    /// Preclub (&lt;7), Menores (7-10), Transición (11-13), Prejuvenil (14), Juvenil (15-17), Mayores (18+).
    /// </summary>
    public static string ResolveClubCategoryByAge(int age)
    {
        return age switch
        {
            < 7 => "PRECLUB",
            >= 7 and <= 10 => "MENORES",
            >= 11 and <= 13 => "TRANSICION",
            14 => "PREJUVENIL",
            >= 15 and <= 17 => "JUVENIL",
            _ => "MAYORES"
        };
    }

    public static string ResolveClubCategoryByBirthDate(DateTime? birthDate, DateTime? referenceDate = null)
    {
        var age = CalculateAge(birthDate, referenceDate);
        return age.HasValue ? ResolveClubCategoryByAge(age.Value) : "MAYORES";
    }

    public static string ResolveModalityFromSede(int? sedeId, string? sedeNombre = null)
    {
        if (!string.IsNullOrWhiteSpace(sedeNombre))
        {
            if (sedeNombre.Contains("CLUB", StringComparison.OrdinalIgnoreCase))
                return ModalidadClub;
            if (sedeNombre.Contains("ESCUELA", StringComparison.OrdinalIgnoreCase))
                return ModalidadEscuela;
        }

        return sedeId == ClubSedeId ? ModalidadClub : ModalidadEscuela;
    }

    public static string ValidateAndResolveCategory(
        string modalidad,
        string? requestedCategory,
        DateTime? birthDate,
        DateTime? referenceDate = null)
    {
        var normModality = modalidad.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(requestedCategory))
        {
            var normCat = requestedCategory.Trim().ToUpperInvariant();
            if (normModality == ModalidadEscuela && !EscuelaCategories.Contains(normCat))
            {
                throw new ArgumentException(
                    $"La categoría '{requestedCategory}' no pertenece a ESCUELA. Categorías válidas: {string.Join(", ", EscuelaCategories)}.");
            }

            if (normModality == ModalidadClub && !ClubCategories.Contains(normCat))
            {
                throw new ArgumentException(
                    $"La categoría '{requestedCategory}' no pertenece a CLUB. Categorías válidas: {string.Join(", ", ClubCategories)}.");
            }

            if (!AllCategories.Contains(normCat))
            {
                throw new ArgumentException($"La categoría '{requestedCategory}' no es válida.");
            }

            return normCat;
        }

        return normModality == ModalidadClub
            ? ResolveClubCategoryByBirthDate(birthDate, referenceDate)
            : "PRINCIPIANTE";
    }

    public static string NormalizeThemePreference(string? theme)
    {
        if (string.IsNullOrWhiteSpace(theme))
            return "dark";

        var normalized = theme.Trim().ToLowerInvariant();
        if (normalized is not ("light" or "dark"))
            throw new ArgumentException("La preferencia de tema solo admite 'light' o 'dark'.");

        return normalized;
    }
}
