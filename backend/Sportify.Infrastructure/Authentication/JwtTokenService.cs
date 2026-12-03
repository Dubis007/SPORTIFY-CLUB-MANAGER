using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Sportify.Application.DTOs.Auth;
using Sportify.Application.Interfaces;
using Sportify.Domain.Entities;

namespace Sportify.Infrastructure.Authentication;

public class JwtTokenService : IJwtTokenService
{
    private readonly IConfiguration _configuration;

    public JwtTokenService(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public SessionToken GenerateToken(Usuario usuario, string role, DateTime sessionLimitUtc)
    {
        var secret = _configuration["JwtSettings:Secret"]
            ?? throw new InvalidOperationException("JwtSettings:Secret no esta configurado.");
        var issuer = _configuration["JwtSettings:Issuer"]
            ?? throw new InvalidOperationException("JwtSettings:Issuer no esta configurado.");
        var audience = _configuration["JwtSettings:Audience"]
            ?? throw new InvalidOperationException("JwtSettings:Audience no esta configurado.");
        var expirationMinutesStr = _configuration["JwtSettings:ExpirationMinutes"] ?? "60";

        if (!int.TryParse(expirationMinutesStr, out var expirationMinutes))
            expirationMinutes = 60;

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var now = DateTime.UtcNow;
        var expires = now.AddMinutes(expirationMinutes);
        if (expires > sessionLimitUtc)
            expires = sessionLimitUtc;

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, usuario.Id.ToString()),
            new(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, usuario.Correo),
            new(ClaimTypes.Role, role),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Iat, ToUnix(now), ClaimValueTypes.Integer64),
            new(SessionClaims.Limit, ToUnix(sessionLimitUtc), ClaimValueTypes.Integer64),
            new(SessionClaims.Credential, ComputeCredential(usuario, secret))
        };

        if (!string.Equals(role, "SUPERADMIN", StringComparison.OrdinalIgnoreCase) && usuario.ClubId.HasValue)
        {
            claims.Add(new Claim(SessionClaims.ClubId, usuario.ClubId.Value.ToString(), ClaimValueTypes.Integer32));
            if (!string.IsNullOrWhiteSpace(usuario.Club?.Nombre))
                claims.Add(new Claim(SessionClaims.ClubName, usuario.Club.Nombre));
        }

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: expires,
            signingCredentials: credentials
        );

        return new SessionToken(new JwtSecurityTokenHandler().WriteToken(token), token.ValidTo);
    }

    public bool MatchesCredential(Usuario usuario, string? credential)
    {
        var secret = _configuration["JwtSettings:Secret"];
        return !string.IsNullOrWhiteSpace(secret)
            && !string.IsNullOrEmpty(credential)
            && CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(credential), Encoding.UTF8.GetBytes(ComputeCredential(usuario, secret)));
    }

    // Huella con llave: del JWT, que cualquiera puede leer, no se saca nada sobre la contraseña
    private static string ComputeCredential(Usuario usuario, string secret) =>
        Base64UrlEncoder.Encode(HMACSHA256.HashData(
            Encoding.UTF8.GetBytes($"SESSION::{secret}"), Encoding.UTF8.GetBytes($"{usuario.Id}:{usuario.ContrasenaHash}")));

    private static string ToUnix(DateTime utc) => new DateTimeOffset(utc).ToUnixTimeSeconds().ToString();

    public bool ValidateJwtToken(string? jwtToken, out int userId, out string role)
    {
        userId = 0;
        role = string.Empty;

        if (string.IsNullOrWhiteSpace(jwtToken))
            return false;

        var secret = _configuration["JwtSettings:Secret"];
        var issuer = _configuration["JwtSettings:Issuer"];
        var audience = _configuration["JwtSettings:Audience"];

        if (string.IsNullOrWhiteSpace(secret))
            return false;

        try
        {
            var handler = new JwtSecurityTokenHandler();
            var parameters = new TokenValidationParameters
            {
                ValidateIssuer = !string.IsNullOrWhiteSpace(issuer),
                ValidateAudience = !string.IsNullOrWhiteSpace(audience),
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = issuer,
                ValidAudience = audience,
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret)),
                ClockSkew = TimeSpan.FromMinutes(1)
            };

            var principal = handler.ValidateToken(jwtToken, parameters, out _);
            var subClaim = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value
                        ?? principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
            if (!int.TryParse(subClaim, out userId))
                return false;

            role = principal.FindFirst(ClaimTypes.Role)?.Value ?? string.Empty;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public string GenerateCsrfToken(int userId)
    {
        var secret = _configuration["JwtSettings:Secret"];
        if (string.IsNullOrWhiteSpace(secret))
            throw new InvalidOperationException("JwtSettings:Secret no esta configurado.");

        var issuedAtUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var payload = $"{userId}:{issuedAtUnix}:{nonce}";
        var payloadBytes = Encoding.UTF8.GetBytes(payload);
        var signature = ComputeHmac(payloadBytes, secret);

        return $"{Base64UrlEncoder.Encode(payloadBytes)}.{Base64UrlEncoder.Encode(signature)}";
    }

    public bool ValidateCsrfToken(string? csrfToken, int expectedUserId)
    {
        // Un token sin usuario no identifica ninguna sesión: antes servía para cualquiera
        if (string.IsNullOrWhiteSpace(csrfToken) || expectedUserId <= 0)
            return false;

        var parts = csrfToken.Split('.');
        if (parts.Length != 2)
            return false;

        // Sin secreto configurado no se acepta ningún token: no existe una llave por defecto
        var secret = _configuration["JwtSettings:Secret"];
        if (string.IsNullOrWhiteSpace(secret))
            return false;

        try
        {
            var payloadBytes = Base64UrlEncoder.DecodeBytes(parts[0]);
            var providedSig = Base64UrlEncoder.DecodeBytes(parts[1]);
            var expectedSig = ComputeHmac(payloadBytes, secret);

            if (!CryptographicOperations.FixedTimeEquals(providedSig, expectedSig))
                return false;

            var payload = Encoding.UTF8.GetString(payloadBytes);
            var segments = payload.Split(':');
            if (segments.Length != 3)
                return false;

            if (!int.TryParse(segments[0], out var tokenUserId) || !long.TryParse(segments[1], out var issuedUnix))
                return false;

            if (tokenUserId != expectedUserId)
                return false;

            var ageSeconds = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - issuedUnix;
            if (ageSeconds < -60 || ageSeconds > 8 * 3600)
                return false;

            return true;
        }
        catch
        {
            return false;
        }
    }

    private static byte[] ComputeHmac(byte[] data, string secret)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes($"CSRF::{secret}"));
        return hmac.ComputeHash(data);
    }
}
