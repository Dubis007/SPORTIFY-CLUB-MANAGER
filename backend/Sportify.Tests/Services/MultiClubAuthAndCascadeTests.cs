using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Moq;
using Sportify.Api.Middlewares;
using Sportify.Application.DTOs.Auth;
using Sportify.Application.Exceptions;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;
using Sportify.Infrastructure.Security;

namespace Sportify.Tests.Services;

public class MultiClubAuthAndCascadeTests
{
    private static readonly string SamplePass = "ClavePrueba" + "2026!";

    [Fact]
    public async Task LoginAsync_WhenClubIsSuspended_ThrowsClubSuspendedExceptionForAllClubRoles()
    {
        var hash = BCrypt.Net.BCrypt.HashPassword(SamplePass);
        var panteras = new Club
        {
            Id = 3,
            Nombre = "Panteras",
            Codigo = "panteras",
            Activo = false,
            EstadoLicencia = Club.EstadoSuspendidoPago,
            MotivoSuspension = "Factura mensual vencida"
        };

        var userRepo = new Mock<IUserRepository>();
        var jwtService = new Mock<IJwtTokenService>();

        foreach (var rol in new[] { "ADMIN", "CONTADOR", "ENTRENADOR", "MIEMBRO" })
        {
            var correo = $"{rol.ToLowerInvariant()}.panteras@sportify.test";
            userRepo.Setup(r => r.GetByEmailAsync(correo)).ReturnsAsync(new Usuario
            {
                Id = 30,
                ClubId = panteras.Id,
                Club = panteras,
                Correo = correo,
                ContrasenaHash = hash,
                Activo = true,
                UsuarioRoles = [new UsuarioRol { Rol = new Rol { Nombre = rol } }]
            });

            var authService = new AuthService(userRepo.Object, jwtService.Object);
            var ex = await Assert.ThrowsAsync<ClubSuspendedException>(() =>
                authService.LoginAsync(new LoginDto { Correo = correo, Contrasena = SamplePass }));

            Assert.Contains("Panteras", ex.Message);
            Assert.Contains("Factura mensual vencida", ex.Message);
        }
    }

    [Fact]
    public async Task RenewAsync_WhenClubBecomesSuspendedMidSession_ThrowsClubSuspendedException()
    {
        var panteras = new Club
        {
            Id = 3,
            Nombre = "Panteras",
            Codigo = "panteras",
            Activo = false,
            EstadoLicencia = Club.EstadoSuspendidoPago
        };

        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(r => r.GetByIdAsync(31)).ReturnsAsync(new Usuario
        {
            Id = 31,
            ClubId = 3,
            Club = panteras,
            Correo = "admin.panteras@sportify.test",
            Activo = true,
            UsuarioRoles = [new UsuarioRol { Rol = new Rol { Nombre = "ADMIN" } }]
        });

        var jwtService = new Mock<IJwtTokenService>();
        var authService = new AuthService(userRepo.Object, jwtService.Object);

        await Assert.ThrowsAsync<ClubSuspendedException>(() =>
            authService.RenewAsync(new CurrentSession(31, DateTime.UtcNow.AddHours(2), "cred-ok")));
    }

    [Fact]
    public async Task TenantRlsMiddleware_WhenClubSuspended_BlocksActiveJwtWith403ProblemDetailsAndCode()
    {
        var nextCalled = false;
        var middleware = new TenantRlsMiddleware(_ =>
        {
            nextCalled = true;
            return Task.CompletedTask;
        });

        var httpContext = new DefaultHttpContext();
        httpContext.Response.Body = new MemoryStream();
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, "31"),
            new Claim(ClaimTypes.Role, "ADMIN"),
            new Claim(SessionClaims.ClubId, "3")
        ], "Bearer"));

        var evaluator = new Mock<IClubAccessEvaluator>();
        evaluator
            .Setup(e => e.EvaluateAsync(31, 3, "ADMIN", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ClubAccessDecision(
                ClubAccessStatus.ClubSuspended,
                3,
                ClubSuspendedException.BuildMessage("Panteras", "Mora de licencia")));

        var rlsContext = new TenantRlsContext();
        await middleware.InvokeAsync(httpContext, rlsContext, evaluator.Object);

        Assert.False(nextCalled);
        Assert.Equal(StatusCodes.Status403Forbidden, httpContext.Response.StatusCode);

        httpContext.Response.Body.Position = 0;
        using var doc = await JsonDocument.ParseAsync(httpContext.Response.Body);
        Assert.Equal(ClubSuspendedException.ErrorCode, doc.RootElement.GetProperty("code").GetString());
        Assert.Contains("Panteras", doc.RootElement.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task TenantRlsMiddleware_BlocksSpoofedHeaderForAdmin_ButAllowsSupportClubForSuperAdmin()
    {
        int? capturedClubForAdmin = null;
        var adminMiddleware = new TenantRlsMiddleware(_ =>
        {
            capturedClubForAdmin = TenantRlsContext.Current?.ClubId;
            return Task.CompletedTask;
        });

        var adminHttp = new DefaultHttpContext();
        adminHttp.Request.Headers[TenantRlsMiddleware.SupportClubHeader] = "3"; // Intento de saltar de Hormigueros (2) a Panteras (3)
        adminHttp.User = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, "20"),
            new Claim(ClaimTypes.Role, "ADMIN"),
            new Claim(SessionClaims.ClubId, "2")
        ], "Bearer"));

        var evaluator = new Mock<IClubAccessEvaluator>();
        evaluator
            .Setup(e => e.EvaluateAsync(20, 2, "ADMIN", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ClubAccessDecision(ClubAccessStatus.Allowed, 2));

        await adminMiddleware.InvokeAsync(adminHttp, new TenantRlsContext(), evaluator.Object);
        Assert.Equal(2, capturedClubForAdmin);

        int? capturedClubForSuperAdmin = null;
        var superMiddleware = new TenantRlsMiddleware(_ =>
        {
            capturedClubForSuperAdmin = TenantRlsContext.Current?.ClubId;
            return Task.CompletedTask;
        });

        var superHttp = new DefaultHttpContext();
        superHttp.Request.Headers[TenantRlsMiddleware.SupportClubHeader] = "3";
        superHttp.User = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, "5"),
            new Claim(ClaimTypes.Role, "SUPERADMIN")
        ], "Bearer"));

        evaluator
            .Setup(e => e.EvaluateAsync(5, null, "SUPERADMIN", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ClubAccessDecision(ClubAccessStatus.Allowed, null));

        await superMiddleware.InvokeAsync(superHttp, new TenantRlsContext(), evaluator.Object);
        Assert.Equal(3, capturedClubForSuperAdmin);
    }

    [Fact]
    public async Task VirtualCarnetVerify_WhenClubSuspended_ReturnsClubSuspendidoDynamicallyAndRecoversWhenReactivated()
    {
        var panteras = new Club
        {
            Id = 3,
            Nombre = "Panteras",
            Codigo = "panteras",
            Activo = false,
            EstadoLicencia = Club.EstadoSuspendidoPago,
            MotivoSuspension = "Corte temporal"
        };

        var sedeClub = new Sede { Id = 11, ClubId = 3, CodigoOficial = "CLUB", Nombre = "Panteras Club" };
        var atleta = new Usuario
        {
            Id = 45,
            ClubId = 3,
            Club = panteras,
            SedeId = 11,
            Sede = sedeClub,
            Nombre = "Camila",
            Apellido = "Ríos",
            Activo = true,
            AutorizadoEntrenarEnMora = true,
            Categoria = "JUVENIL",
            CarnetQrToken = "qr-camila-panteras",
            UsuarioRoles = [new UsuarioRol { Rol = new Rol { Nombre = "MIEMBRO" } }]
        };
        atleta.CarnetQrHuella = VirtualCarnetService.FingerprintOf(atleta);

        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(r => r.GetByCarnetQrTokenAsync("qr-camila-panteras")).ReturnsAsync(atleta);

        var fileStorage = new Mock<IFileStorageService>();
        var paymentRepo = new Mock<IPaymentRepository>();
        paymentRepo.Setup(p => p.GetLiquidacionesByUserAsync(45)).ReturnsAsync([]);

        var service = new VirtualCarnetService(userRepo.Object, fileStorage.Object, paymentRepo.Object);

        var suspendido = await service.VerifyByQrTokenAsync("qr-camila-panteras");
        Assert.NotNull(suspendido);
        Assert.Equal("CLUB_SUSPENDIDO", suspendido!.EstadoCarnet);
        Assert.True(suspendido.ClubSuspendido);
        Assert.False(suspendido.AptoBeneficiosComerciales);
        Assert.Contains("Panteras", suspendido.MotivoEstado);

        panteras.Activo = true;
        panteras.EstadoLicencia = Club.EstadoActivo;
        panteras.MotivoSuspension = null;

        var reactivado = await service.VerifyByQrTokenAsync("qr-camila-panteras");
        Assert.NotNull(reactivado);
        Assert.Equal("ACTIVO", reactivado!.EstadoCarnet);
        Assert.False(reactivado.ClubSuspendido);
        Assert.True(reactivado.AptoBeneficiosComerciales);
    }

    [Fact]
    public void MultiClubSchemaInitializer_RolesBootstrapSetsCreadoEnDescripcionAndRepairsZeroDates()
    {
        var sql = Sportify.Infrastructure.Persistence.MultiClubSchemaInitializer.EnsureRolesAndOfficialSedesSql;

        Assert.Contains("INSERT IGNORE INTO Roles (Id, Nombre, Descripcion, CreadoEn)", sql);
        Assert.Contains("(5, 'SUPERADMIN'", sql);
        Assert.Contains("UTC_TIMESTAMP()", sql);
        Assert.Contains("UPDATE Roles", sql);
        Assert.Contains("LIKE '0000%'", sql);
    }
}
