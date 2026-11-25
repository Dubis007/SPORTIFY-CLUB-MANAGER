using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Sportify.Api.Middlewares;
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
        var jwt = service.GenerateToken(userId: 7, email: "carlos@sportify.com", role: "CONTADOR");

        var isValid = service.ValidateJwtToken(jwt, out var userId, out var role);

        Assert.True(isValid);
        Assert.Equal(7, userId);
        Assert.Equal("CONTADOR", role);
        Assert.False(service.ValidateJwtToken(jwt + "tampered", out _, out _));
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
