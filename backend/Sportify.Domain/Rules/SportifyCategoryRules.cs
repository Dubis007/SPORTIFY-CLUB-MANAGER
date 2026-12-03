using Sportify.Domain.Entities;
using Sportify.Domain.Time;

namespace Sportify.Domain.Rules;

/// <summary>
/// Reglas oficiales de modalidades (ESCUELA y CLUB), categorías deportivas por edad y tipos de documento (CC, TI).
/// </summary>
public static class SportifyCategoryRules
{
    public const int EscuelaSedeId = 1;
    public const int ClubSedeId = 2;

    /// <summary>De ESCUELA y CLUB salen las categorías, la promoción y los carnets: nunca se eliminan ni pueden quedar ambas inactivas.</summary>
    public static bool IsOfficialSede(int sedeId) => sedeId is EscuelaSedeId or ClubSedeId;

    /// <summary>Comprueba si un código oficial de sede corresponde a una modalidad institucional (ESCUELA o CLUB).</summary>
    public static bool IsOfficialCode(string? codigoOficial) =>
        string.Equals(codigoOficial, ModalidadEscuela, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(codigoOficial, ModalidadClub, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Determina si la entidad Sede representa una modalidad oficial del club (por CodigoOficial en multi-club,
    /// o por Id heredado 1/2 en el club por defecto cuando CodigoOficial no fue informado).
    /// </summary>
    public static bool IsOfficialSede(Sede sede) =>
        IsOfficialCode(sede.CodigoOficial) ||
        (string.IsNullOrWhiteSpace(sede.CodigoOficial) && sede.ClubId <= Club.DefaultClubId && IsOfficialSede(sede.Id));

    /// <summary>Devuelve el código oficial opuesto (ESCUELA ↔ CLUB) para una sede oficial.</summary>
    public static string GetOtherOfficialCode(Sede sede)
    {
        if (string.Equals(sede.CodigoOficial, ModalidadEscuela, StringComparison.OrdinalIgnoreCase))
            return ModalidadClub;
        if (string.Equals(sede.CodigoOficial, ModalidadClub, StringComparison.OrdinalIgnoreCase))
            return ModalidadEscuela;

        return GetOtherOfficialSedeId(sede.Id) == ClubSedeId ? ModalidadClub : ModalidadEscuela;
    }

    /// <summary>Devuelve el identificador de la otra sede oficial (ESCUELA ↔ CLUB).</summary>
    public static int GetOtherOfficialSedeId(int sedeId) => sedeId switch
    {
        EscuelaSedeId => ClubSedeId,
        ClubSedeId => EscuelaSedeId,
        _ => throw new ArgumentException($"La sede Id={sedeId} no corresponde a una modalidad oficial (ESCUELA o CLUB).", nameof(sedeId))
    };

    /// <summary>
    /// Traslada un deportista a otra sede recalculando modalidad y categoría con las mismas reglas del cambio manual de sede.
    /// </summary>
    public static void TransferAthleteToSede(Usuario athlete, Sede destino, DateTime nowColombia)
    {
        var modalidadDestino = ResolveModalityFromSede(destino.Id, destino.Nombre, destino.CodigoOficial);
        athlete.SedeId = destino.Id;
        athlete.Sede = destino;
        athlete.Categoria = ValidateAndResolveCategory(modalidadDestino, null, athlete.FechaNacimiento, nowColombia.Date);
        athlete.CategoriaAsignadaManualmente = false;
        athlete.ActualizadoEn = nowColombia;
    }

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

    /// <summary>Una CC tiene hasta 10 dígitos y una TI hasta 11; las cédulas antiguas pueden ser más cortas.</summary>
    public const int MinDocumentDigits = 5;
    public const int MaxDocumentDigits = 11;
    private const int MaxProvisionalSuffixLength = 12;

    /// <summary>
    /// Número real de CC o TI: solo dígitos, entre 5 y 11. Se quitan los puntos y espacios con los que se suele
    /// escribir (1.012.345.678). Antes se guardaba cualquier texto: en la prueba se aceptaron 80 caracteres con letras.
    /// </summary>
    public static string ValidateDocumentNumber(string? numeroDocumento, string campo = "número de documento")
    {
        var limpio = (numeroDocumento ?? string.Empty).Trim().Replace(".", string.Empty).Replace(" ", string.Empty);
        if (limpio.Length is < MinDocumentDigits or > MaxDocumentDigits || !limpio.All(char.IsAsciiDigit))
        {
            throw new ArgumentException(
                $"El {campo} debe tener solo dígitos, entre {MinDocumentDigits} y {MaxDocumentDigits}.");
        }

        return limpio;
    }

    /// <summary>
    /// Documento que se va a guardar al crear o editar un usuario. Vacío se convierte en provisional, un provisional
    /// (PROV- y hasta 12 letras o dígitos) se conserva y cualquier otro valor tiene que ser un documento real.
    /// </summary>
    public static (string NumeroDocumento, bool EsProvisional) NormalizeDocumentForWrite(string? numeroDocumento, int? seedId = null)
    {
        var (numero, esProvisional) = NormalizeOrGenerateProvisionalDocument(numeroDocumento, seedId);
        if (!esProvisional)
            return (ValidateDocumentNumber(numero), false);

        var sufijo = numero[5..];
        if (sufijo.Length is 0 or > MaxProvisionalSuffixLength || !sufijo.All(char.IsAsciiLetterOrDigit))
        {
            throw new ArgumentException(
                $"El documento provisional '{numero}' no es válido: debe ser PROV- seguido de hasta {MaxProvisionalSuffixLength} letras o dígitos.");
        }

        return (numero.ToUpperInvariant(), true);
    }

    /// <summary>Nadie en el club nació antes: una fecha anterior es un año mal escrito (0012, 1812).</summary>
    public static readonly DateTime MinBirthDate = new(1900, 1, 1);

    /// <summary>
    /// Fecha de nacimiento sin hora, entre 1900 y hoy en Colombia. Antes se guardaba cualquiera: con una futura la edad
    /// quedaba en cero y el deportista pasaba a PRECLUB.
    /// </summary>
    public static DateTime? ValidateBirthDate(DateTime? birthDate)
    {
        if (birthDate is null)
            return null;

        var fecha = birthDate.Value.Date;
        if (fecha < MinBirthDate || fecha > ColombiaClock.Today)
            throw new ArgumentException("La fecha de nacimiento debe estar entre 1900 y hoy.");

        return fecha;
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

    /// <summary>Categoría del deportista: la asignada o, si no tiene, la que le toca por su modalidad y su edad.</summary>
    public static string ResolveMemberCategory(Usuario usuario)
    {
        if (!string.IsNullOrWhiteSpace(usuario.Categoria))
            return usuario.Categoria.ToUpperInvariant();

        return ResolveModalityFromSede(usuario.SedeId, usuario.Sede?.Nombre, usuario.Sede?.CodigoOficial) == ModalidadClub
            ? ResolveClubCategoryByBirthDate(usuario.FechaNacimiento)
            : "PRINCIPIANTE";
    }

    /// <summary>Una sesión es para una categoría o, si no la tiene, para todas.</summary>
    public static bool IsTrainingForCategory(string? categoriaSesion, string categoriaDeportista) =>
        string.IsNullOrWhiteSpace(categoriaSesion) ||
        string.Equals(categoriaSesion, categoriaDeportista, StringComparison.OrdinalIgnoreCase);

    public static string ResolveModalityFromSede(int? sedeId, string? sedeNombre = null, string? codigoOficial = null)
    {
        if (!string.IsNullOrWhiteSpace(codigoOficial))
        {
            if (string.Equals(codigoOficial, ModalidadClub, StringComparison.OrdinalIgnoreCase))
                return ModalidadClub;
            if (string.Equals(codigoOficial, ModalidadEscuela, StringComparison.OrdinalIgnoreCase))
                return ModalidadEscuela;
        }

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

    /// <summary>Tema que sigue el claro u oscuro del dispositivo. Es el de las cuentas nuevas.</summary>
    public const string ThemeSystem = "system";

    /// <summary>
    /// Tema elegido por el usuario: "light" o "dark" lo fijan, y "system" sigue al dispositivo. Sin valor se toma
    /// "system", así que una cuenta nueva ve la aplicación como tenga configurado su teléfono o computador.
    /// </summary>
    public static string NormalizeThemePreference(string? theme)
    {
        if (string.IsNullOrWhiteSpace(theme))
            return ThemeSystem;

        var normalized = theme.Trim().ToLowerInvariant();
        if (normalized is not ("light" or "dark" or ThemeSystem))
            throw new ArgumentException("La preferencia de tema solo admite 'light', 'dark' o 'system'.");

        return normalized;
    }

    /// <summary>
    /// Tema guardado tal como se le envía al cliente. Un valor vacío o desconocido se toma como "system" en lugar de
    /// fallar al iniciar sesión. Las cuentas que ya tenían "light" o "dark" los conservan.
    /// </summary>
    public static string StoredThemePreferenceOrSystem(string? stored) =>
        stored?.Trim().ToLowerInvariant() switch
        {
            "light" => "light",
            "dark" => "dark",
            _ => ThemeSystem
        };
}
