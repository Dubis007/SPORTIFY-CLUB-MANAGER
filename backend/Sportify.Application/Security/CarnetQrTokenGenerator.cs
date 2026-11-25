using System.Security.Cryptography;
using System.Text.Json;

namespace Sportify.Application.Security;

/// <summary>
/// Código QR público del carnet. Con el token cualquiera ve, sin iniciar sesión, el nombre, el rol, la categoría y la foto
/// del titular, así que se saca del generador criptográfico (256 bits).
/// </summary>
public static class CarnetQrTokenGenerator
{
    /// <summary>Largo del token: 32 bytes aleatorios en hexadecimal.</summary>
    public const int TokenLength = 64;

    public static string NewToken() => RandomNumberGenerator.GetHexString(TokenLength, lowercase: true);

    /// <summary>
    /// Huella de los datos que muestra el carnet. El código solo vale con los datos de cuando se generó: si cambian, se
    /// genera otro. El estado (activo, en mora) no entra en la huella porque se calcula en cada lectura.
    /// </summary>
    public static string Fingerprint(string nombreCompleto, string rol, string modalidad, string? categoria, string? foto) =>
        Convert.ToHexStringLower(SHA256.HashData(
            JsonSerializer.SerializeToUtf8Bytes(new[] { nombreCompleto, rol, modalidad, categoria, foto })));
}
