using System.Security.Cryptography;

namespace Sportify.Application.Security;

/// <summary>
/// Tokens del QR público del carnet. Con el token cualquiera ve, sin iniciar sesión, el nombre, el rol,
/// la categoría y la foto del titular, así que se sacan del generador criptográfico (256 bits).
/// No se usa UUID() de MariaDB: es un UUID de versión 1 (hora + MAC) y a partir de un QR se deducen los demás.
/// </summary>
public static class CarnetQrTokenGenerator
{
    /// <summary>Largo del token: 32 bytes aleatorios en hexadecimal.</summary>
    public const int TokenLength = 64;

    public static string NewToken() => RandomNumberGenerator.GetHexString(TokenLength, lowercase: true);

    /// <summary>
    /// true si el token falta o es un UUID de versión 1 sin guiones (32 caracteres con un '1' en la posición 13),
    /// como los que dejaba el relleno con UUID() al arrancar. Los GUID aleatorios de versión 4 y los tokens
    /// de 64 caracteres se conservan para no invalidar carnets que ya se compartieron.
    /// </summary>
    public static bool NeedsRegeneration(string? token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return true;

        var clean = token.Trim();
        return clean.Length == 32 && clean[12] == '1';
    }
}
