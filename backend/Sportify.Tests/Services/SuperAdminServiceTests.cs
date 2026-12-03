using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Moq;
using Sportify.Api.Middlewares;
using Sportify.Application.DTOs.SuperAdmin;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;
using Sportify.Infrastructure.Security;

namespace Sportify.Tests.Services;

public class SuperAdminServiceTests
{
    private static readonly string InitialAdminKey = "AccesoClub" + "2026!";

    [Fact]
    public async Task CreateClubAsync_ProvisionsOfficialEscuelaAndClubLocationsPlansAndInitialAdmin()
    {
        Club? capturedClub = null;
        Sede? capturedEscuela = null;
        Sede? capturedClubSede = null;
        IReadOnlyList<PlanMembresia>? capturedPlans = null;
        Usuario? capturedAdmin = null;

        var repo = new Mock<ISuperAdminRepository>();
        repo.Setup(r => r.ClubCodeExistsAsync("club-hormigueros", null)).ReturnsAsync(false);
        repo.Setup(r => r.EmailExistsGlobalAsync("admin.hormigueros@sportify.test")).ReturnsAsync(false);
        repo.Setup(r => r.ProvisionClubWithDefaultsAsync(
                It.IsAny<Club>(),
                It.IsAny<Sede>(),
                It.IsAny<Sede>(),
                It.IsAny<IReadOnlyList<PlanMembresia>>(),
                It.IsAny<Usuario>()))
            .Callback<Club, Sede, Sede, IReadOnlyList<PlanMembresia>, Usuario>((c, e, cl, pl, adm) =>
            {
                c.Id = 2;
                capturedClub = c;
                capturedEscuela = e;
                capturedClubSede = cl;
                capturedPlans = pl;
                capturedAdmin = adm;
            })
            .ReturnsAsync(() => capturedClub!);

        repo.Setup(r => r.BuildOverviewAsync(It.IsAny<DateTime>()))
            .ReturnsAsync(new SuperAdminPlatformOverviewDto
            {
                TotalClubes = 1,
                Clubes =
                [
                    new ClubLicenseSummaryDto
                    {
                        Id = 2,
                        Nombre = "Club Hormigueros",
                        Codigo = "club-hormigueros",
                        Activo = true,
                        EstaOperativo = true,
                        EstadoLicencia = Club.EstadoActivo,
                        SedesCount = 2,
                        AdminsActivos = 1
                    }
                ]
            });

        var service = new SuperAdminService(repo.Object);
        var result = await service.CreateClubAsync(new CreateClubDto
        {
            Nombre = "Club Hormigueros",
            Ciudad = "Cali",
            PlanLicencia = Club.PlanMensual,
            ValorLicenciaCOP = 190_000m,
            AdminNombre = "Laura",
            AdminApellido = "Gómez",
            AdminCorreo = "admin.hormigueros@sportify.test",
            AdminContrasena = InitialAdminKey,
            PlanEscuelaPrecioCOP = 65_000m,
            PlanClubPrecioCOP = 130_000m
        });

        Assert.Equal("club-hormigueros", result.Codigo);
        Assert.NotNull(capturedEscuela);
        Assert.Equal("ESCUELA", capturedEscuela!.CodigoOficial);
        Assert.NotNull(capturedClubSede);
        Assert.Equal("CLUB", capturedClubSede!.CodigoOficial);
        Assert.Equal(2, capturedPlans!.Count);
        Assert.Equal("admin.hormigueros@sportify.test", capturedAdmin!.Correo);
    }

    [Fact]
    public async Task SetClubCascadeStatusAsync_RequiresReasonOnSuspensionAndRestoresOnActivation()
    {
        var panteras = new Club
        {
            Id = 3,
            Nombre = "Panteras",
            Codigo = "panteras",
            Activo = true,
            EstadoLicencia = Club.EstadoActivo
        };

        var repo = new Mock<ISuperAdminRepository>();
        repo.Setup(r => r.GetClubByIdAsync(3)).ReturnsAsync(panteras);
        repo.Setup(r => r.CountClubUsersAsync(3)).ReturnsAsync((14, 2));

        var service = new SuperAdminService(repo.Object);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.SetClubCascadeStatusAsync(3, new SetClubCascadeStatusDto { Activo = false, Motivo = "" }));

        var suspended = await service.SetClubCascadeStatusAsync(3, new SetClubCascadeStatusDto
        {
            Activo = false,
            EstadoLicencia = Club.EstadoSuspendidoPago,
            Motivo = "Falta de pago mensualidad nube"
        });

        Assert.False(suspended.Activo);
        Assert.Equal(Club.EstadoSuspendidoPago, suspended.EstadoLicencia);
        Assert.Equal(14, suspended.UsuariosAfectadosEnCascada);
        Assert.Equal(2, suspended.AdminsEnClub);

        var reactivated = await service.SetClubCascadeStatusAsync(3, new SetClubCascadeStatusDto
        {
            Activo = true
        });

        Assert.True(reactivated.Activo);
        Assert.Equal(Club.EstadoActivo, reactivated.EstadoLicencia);
        Assert.Null(reactivated.MotivoSuspension);
    }

    [Fact]
    public async Task SetClubAdminStatusAsync_SupportsIndividualDisableOrCascadeClubSuspension()
    {
        var panteras = new Club { Id = 3, Nombre = "Panteras", Codigo = "panteras", Activo = true, EstadoLicencia = Club.EstadoActivo };
        var admin = new Usuario { Id = 30, ClubId = 3, Nombre = "Diego", Apellido = "Paz", Correo = "admin.panteras@sportify.test", Activo = true };

        var repo = new Mock<ISuperAdminRepository>();
        repo.Setup(r => r.GetClubByIdAsync(3)).ReturnsAsync(panteras);
        repo.Setup(r => r.GetClubAdminByIdAsync(3, 30)).ReturnsAsync(admin);

        var service = new SuperAdminService(repo.Object);

        await service.SetClubAdminStatusAsync(3, 30, new SetClubAdminStatusDto
        {
            Activo = false,
            SuspenderTodoElClubEnCascada = false
        });
        Assert.False(admin.Activo);
        Assert.True(panteras.Activo);

        await service.SetClubAdminStatusAsync(3, 30, new SetClubAdminStatusDto
        {
            Activo = false,
            SuspenderTodoElClubEnCascada = true,
            Motivo = "Bloqueo completo por mora SaaS"
        });
        Assert.False(panteras.Activo);
        Assert.Equal(Club.EstadoSuspendidoPago, panteras.EstadoLicencia);
    }

    [Fact]
    public async Task RegisterLicensePaymentAsync_EnforcesMin1000CopExtendsExpirationAndReactivatesSuspendedClub()
    {
        var panteras = new Club
        {
            Id = 3,
            Nombre = "Panteras",
            Codigo = "panteras",
            Activo = false,
            EstadoLicencia = Club.EstadoSuspendidoPago,
            MotivoSuspension = "Corte por mora",
            FechaVencimientoLicencia = DateTime.UtcNow.Date.AddDays(-5)
        };

        var repo = new Mock<ISuperAdminRepository>();
        repo.Setup(r => r.GetClubByIdAsync(3)).ReturnsAsync(panteras);
        repo.Setup(r => r.AddLicensePaymentAsync(It.IsAny<PagoLicenciaClub>(), It.IsAny<Club>()))
            .ReturnsAsync((PagoLicenciaClub p, Club _) =>
            {
                p.Id = 99;
                return p;
            });

        var service = new SuperAdminService(repo.Object);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.RegisterLicensePaymentAsync(3, new RegisterLicensePaymentDto
            {
                MontoCOP = 500m,
                PeriodoCubierto = "Diciembre 2026"
            }, 5, "superadmin@sportify.com"));

        var payment = await service.RegisterLicensePaymentAsync(3, new RegisterLicensePaymentDto
        {
            MontoCOP = 180_000m,
            PlanLicencia = Club.PlanMensual,
            PeriodoCubierto = "Diciembre 2026",
            MetodoPago = "TRANSFERENCIA",
            Referencia = "TRX-9001",
            ReactivarClubAutomaticamente = true
        }, 5, "superadmin@sportify.com");

        Assert.Equal(99, payment.Id);
        Assert.True(panteras.Activo);
        Assert.Equal(Club.EstadoActivo, panteras.EstadoLicencia);
        Assert.Null(panteras.MotivoSuspension);
        Assert.True(panteras.FechaVencimientoLicencia > DateTime.UtcNow.Date.AddDays(20));
    }

    [Fact]
    public async Task TenantRlsMiddleware_SuperAdminWithoutSupportClubHeader_RejectsOperationalRouteButAllowsSuperAdminRoute()
    {
        var middleware = new TenantRlsMiddleware(_ => Task.CompletedTask);
        var evaluator = new Mock<IClubAccessEvaluator>();
        evaluator
            .Setup(e => e.EvaluateAsync(5, null, "SUPERADMIN", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ClubAccessDecision(ClubAccessStatus.Allowed, null));

        var operationalCtx = new DefaultHttpContext();
        operationalCtx.Request.Path = "/api/users";
        operationalCtx.Response.Body = new MemoryStream();
        operationalCtx.User = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, "5"),
            new Claim(ClaimTypes.Role, "SUPERADMIN")
        ], "Bearer"));

        await middleware.InvokeAsync(operationalCtx, new TenantRlsContext(), evaluator.Object);
        Assert.Equal(StatusCodes.Status400BadRequest, operationalCtx.Response.StatusCode);

        var globalCtx = new DefaultHttpContext();
        globalCtx.Request.Path = "/api/superadmin/overview";
        globalCtx.User = operationalCtx.User;

        await middleware.InvokeAsync(globalCtx, new TenantRlsContext(), evaluator.Object);
        Assert.Equal(StatusCodes.Status200OK, globalCtx.Response.StatusCode);
    }
}
