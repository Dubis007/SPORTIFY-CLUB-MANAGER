using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Sportify.Api.Extensions;
using Sportify.Api.Middlewares;
using Sportify.Application.DTOs.Auth;
using Sportify.Domain.Entities;
using Sportify.Infrastructure.Authentication;

namespace Sportify.Tests.Services;

public class JwtAndCsrfSecurityTests
{
    private static JwtTokenService CreateTokenService()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["JwtSettings:Secret"] = "SPORTIFY_TEST_JWT_AND_CSRF_SECRET_KEY_2026_SECURE!",
                ["JwtSettings:Issuer"] = "SportifyApi",
                ["JwtSettings:Audience"] = "SportifyClients",
                ["JwtSettings:ExpirationMinutes"] = "60"
            })
            .Build();

        return new JwtTokenService(config);
    }

    [Fact]
    public void GenerateToken_Y_ValidateJwtToken_ValidaFirmaYClaimsCorrectamente()
    {
        var service = CreateTokenService();
        var jwt = service.GenerateToken(BuildUser(), "CONTADOR", DateTime.UtcNow.AddHours(12)).Token;

        var isValid = service.ValidateJwtToken(jwt, out var userId, out var role);

        Assert.True(isValid);
        Assert.Equal(7, userId);
        Assert.Equal("CONTADOR", role);
        Assert.False(service.ValidateJwtToken(jwt + "tampered", out _, out _));
    }

    private static Usuario BuildUser(string contrasenaHash = "$2a$11$hash-inicial") => new()
    {
        Id = 7,
        Correo = "carlos@sportify.com",
        ContrasenaHash = contrasenaHash
    };

    private static ClaimsPrincipal ReadPrincipal(string jwt) =>
        new(new ClaimsIdentity(new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().ReadJwtToken(jwt).Claims, "TestAuth"));

    [Fact]
    public void GenerateToken_DuraSesentaMinutosYAnunciaElVencimientoReal()
    {
        var antes = DateTime.UtcNow;
        var token = CreateTokenService().GenerateToken(BuildUser(), "CONTADOR", antes.AddHours(12));

        Assert.InRange((token.ExpiraUtc - antes).TotalMinutes, 59.9, 60.1);
        Assert.Equal(DateTimeKind.Utc, token.ExpiraUtc.Kind);
        Assert.Equal(
            token.ExpiraUtc,
            new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().ReadJwtToken(token.Token).ValidTo);
    }

    [Fact]
    public void GenerateToken_NuncaPasaDelLimiteDeLaSesion()
    {
        var limite = DateTime.UtcNow.AddMinutes(20);

        var token = CreateTokenService().GenerateToken(BuildUser(), "CONTADOR", limite);

        Assert.InRange((limite - token.ExpiraUtc).TotalSeconds, 0, 1);
    }

    [Fact]
    public void ReadSession_TraeElLimiteYLaCredencialDelToken()
    {
        var service = CreateTokenService();
        var usuario = BuildUser();
        var limite = DateTime.UtcNow.AddHours(12);

        var sesion = ReadPrincipal(service.GenerateToken(usuario, "CONTADOR", limite).Token).ReadSession();

        Assert.Equal(7, sesion.UsuarioId);
        Assert.InRange((limite - sesion.LimiteUtc!.Value).TotalSeconds, 0, 1);
        Assert.True(service.MatchesCredential(usuario, sesion.Credencial));
    }

    [Fact]
    public void LaCredencial_DejaDeCoincidirAlCambiarLaContrasenaOElUsuario()
    {
        var service = CreateTokenService();
        var credencial = ReadPrincipal(service.GenerateToken(BuildUser(), "CONTADOR", DateTime.UtcNow.AddHours(12)).Token)
            .FindFirst(SessionClaims.Credential)!.Value;

        Assert.False(service.MatchesCredential(BuildUser("$2a$11$hash-nuevo"), credencial));
        var otro = BuildUser();
        otro.Id = 8;
        Assert.False(service.MatchesCredential(otro, credencial));
        Assert.False(service.MatchesCredential(BuildUser(), null));
        Assert.False(service.MatchesCredential(BuildUser(), ""));
        Assert.DoesNotContain("hash-inicial", credencial);
    }

    [Fact]
    public void ReadSession_DeUnTokenAnteriorSinEsosDatos_NoInventaUnLimite()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "7")], "TestAuth"));

        Assert.Equal(new CurrentSession(7, null, null), principal.ReadSession());
    }

    [Fact]
    public void AppendSessionTokens_LaCookieVenceConLaSesion()
    {
        var context = new DefaultHttpContext();
        var expira = new DateTime(2026, 11, 25, 6, 0, 0, DateTimeKind.Utc);

        context.Response.AppendSessionTokens(new LoginResponseDto { CsrfToken = "csrf.firma", TokenExpira = expira });

        Assert.Equal("csrf.firma", context.Response.Headers["X-CSRF-TOKEN"]);
        Assert.Equal("no-store", context.Response.Headers.CacheControl);
        var cookie = context.Response.Headers.SetCookie.ToString();
        Assert.Contains("expires=Wed, 25 Nov 2026 06:00:00 GMT", cookie);
        Assert.Contains("samesite=strict", cookie);
    }

    [Fact]
    public void GenerateCsrfToken_Y_ValidateCsrfToken_VerificaIntegridadYVinculoDeUsuario()
    {
        var service = CreateTokenService();
        var csrf = service.GenerateCsrfToken(userId: 4);

        Assert.True(service.ValidateCsrfToken(csrf, expectedUserId: 4));
        Assert.False(service.ValidateCsrfToken(csrf, expectedUserId: 99));
        Assert.False(service.ValidateCsrfToken(csrf + "x", expectedUserId: 4));
    }

    [Fact]
    public void TokenCsrf_SinUsuario_NoLeSirveANadie()
    {
        var service = CreateTokenService();
        var anonimo = service.GenerateCsrfToken(userId: 0);

        Assert.False(service.ValidateCsrfToken(anonimo, expectedUserId: 4));
        Assert.False(service.ValidateCsrfToken(anonimo, expectedUserId: 0));
    }

    [Fact]
    public void TokensCsrf_SinSecretoConfigurado_NoUsanUnaLlavePorDefecto()
    {
        var conSecreto = CreateTokenService();
        var sinSecreto = new JwtTokenService(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["JwtSettings:Secret"] = "" })
            .Build());

        Assert.Throws<InvalidOperationException>(() => sinSecreto.GenerateCsrfToken(userId: 4));
        // Un token válido emitido con secreto no se acepta en un servicio que no tiene ninguno
        Assert.False(sinSecreto.ValidateCsrfToken(conSecreto.GenerateCsrfToken(userId: 4), expectedUserId: 4));
    }

    private static DefaultHttpContext BuildContext(string method, string path, int? userId, string? csrf)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;
        context.Response.Body = new MemoryStream();
        if (csrf is not null)
            context.Request.Headers["X-CSRF-TOKEN"] = csrf;
        if (userId is not null)
        {
            context.User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, userId.Value.ToString())], "TestAuth"));
        }
        return context;
    }

    private static async Task<bool> PassesAsync(HttpContext context, JwtTokenService service)
    {
        var nextCalled = false;
        var middleware = new CsrfValidationMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });
        await middleware.InvokeAsync(context, service);
        return nextCalled;
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    [InlineData("delete")]
    public async Task ConSesion_SinToken_LaEscrituraSeRechaza(string method)
    {
        var context = BuildContext(method, "/api/payments/manual", userId: 4, csrf: null);

        Assert.False(await PassesAsync(context, CreateTokenService()));
        Assert.Equal(StatusCodes.Status403Forbidden, context.Response.StatusCode);

        context.Response.Body.Position = 0;
        using var body = await System.Text.Json.JsonDocument.ParseAsync(context.Response.Body);
        Assert.Equal(CsrfValidationMiddleware.InvalidTokenCode, body.RootElement.GetProperty("code").GetString());
        // Es un ProblemDetails como los demás errores de la API, con el código como extensión
        Assert.StartsWith("application/problem+json", context.Response.ContentType);
        Assert.Equal(403, body.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("Acceso denegado", body.RootElement.GetProperty("title").GetString());
        Assert.False(string.IsNullOrWhiteSpace(body.RootElement.GetProperty("detail").GetString()));
        Assert.Equal("/api/payments/manual", body.RootElement.GetProperty("instance").GetString());
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("HEAD")]
    [InlineData("OPTIONS")]
    public async Task ConSesion_LasLecturasNoLoNecesitan(string method)
    {
        Assert.True(await PassesAsync(BuildContext(method, "/api/payments", userId: 4, csrf: null), CreateTokenService()));
    }

    [Theory]
    [InlineData("token.invalido")]
    [InlineData("")]
    [InlineData("sin-punto")]
    public async Task TokenAlterado_SeRechaza(string csrf)
    {
        var context = BuildContext(HttpMethods.Post, "/api/payments", userId: 4, csrf);

        Assert.False(await PassesAsync(context, CreateTokenService()));
        Assert.Equal(StatusCodes.Status403Forbidden, context.Response.StatusCode);
    }

    [Fact]
    public async Task TokenDeOtroUsuario_SeRechaza()
    {
        var service = CreateTokenService();

        Assert.False(await PassesAsync(
            BuildContext(HttpMethods.Delete, "/api/users/9", userId: 4, service.GenerateCsrfToken(userId: 1)), service));
    }

    [Fact]
    public async Task TokenValido_PermiteLaEscritura()
    {
        var service = CreateTokenService();

        Assert.True(await PassesAsync(
            BuildContext(HttpMethods.Post, "/api/payments", userId: 4, service.GenerateCsrfToken(userId: 4)), service));
    }

    [Fact]
    public async Task SinSesion_DecideLaAutorizacion()
    {
        Assert.True(await PassesAsync(BuildContext(HttpMethods.Post, "/api/payments", userId: null, csrf: null), CreateTokenService()));
    }

    [Theory]
    [InlineData("/api/auth/login")]
    [InlineData("/API/Auth/Login/")]
    [InlineData("/api/auth/forgot-password")]
    [InlineData("/api/auth/reset-password")]
    public async Task EntrarORecuperarLaContrasena_NoLoNecesitanAunqueHayaUnaSesionGuardada(string path)
    {
        Assert.True(await PassesAsync(BuildContext(HttpMethods.Post, path, userId: 4, csrf: null), CreateTokenService()));
    }

    [Theory]
    [InlineData("/api/auth/login/otra")]
    [InlineData("/api/auth/renew")]
    [InlineData("/api/authx/login")]
    public async Task LasDemasRutasDeAuth_SiLoNecesitan(string path)
    {
        Assert.False(await PassesAsync(BuildContext(HttpMethods.Post, path, userId: 4, csrf: null), CreateTokenService()));
    }
}
