using System.Text;
using Microsoft.AspNetCore.Http;
using Moq;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;

namespace Sportify.Tests.Services;

public class VirtualCarnetServiceTests
{
    private readonly Mock<IPaymentRepository> _paymentRepository = new();

    [Fact]
    public async Task VerifyByQrTokenAsync_MemberWithActiveMembership_ReturnsActivo()
    {
        var today = Sportify.Domain.Time.ColombiaClock.Today;
        var member = new Usuario
        {
            Id = 4,
            Nombre = "Mario",
            Apellido = "Miembro",
            Activo = true,
            CarnetQrToken = "qr-token-activo-123",
            UsuarioRoles = new List<UsuarioRol> { new() { Rol = new Rol { Nombre = "MIEMBRO" } } },
            Membresias = new List<Membresia>
            {
                new() { Estado = EstadoMembresia.ACTIVA, FechaFin = today.AddDays(10) }
            }
        };

        member.CarnetQrHuella = VirtualCarnetService.FingerprintOf(member);
        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(r => r.GetByCarnetQrTokenAsync("qr-token-activo-123")).ReturnsAsync(member);

        var service = new VirtualCarnetService(userRepo.Object, new Mock<IFileStorageService>().Object, _paymentRepository.Object);
        var qrResult = await service.VerifyByQrTokenAsync("qr-token-activo-123");

        Assert.NotNull(qrResult);
        Assert.Equal("ACTIVO", qrResult!.EstadoCarnet);
        Assert.True(qrResult.AptoBeneficiosComerciales);
    }

    [Fact]
    public async Task VerifyByQrTokenAsync_MemberInOverdueWithoutAuthorization_ReturnsInactivo_ButWithAuthorization_ReturnsActivo()
    {
        var today = Sportify.Domain.Time.ColombiaClock.Today;
        var member = new Usuario
        {
            Id = 4,
            Nombre = "Mario",
            Apellido = "Mora",
            Activo = true,
            AutorizadoEntrenarEnMora = false,
            CarnetQrToken = "qr-token-mora-456",
            UsuarioRoles = new List<UsuarioRol> { new() { Rol = new Rol { Nombre = "MIEMBRO" } } },
            Membresias = new List<Membresia>
            {
                new() { Estado = EstadoMembresia.VENCIDA, FechaFin = today.AddDays(-20) }
            }
        };

        member.CarnetQrHuella = VirtualCarnetService.FingerprintOf(member);
        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(r => r.GetByCarnetQrTokenAsync("qr-token-mora-456")).ReturnsAsync(member);

        var service = new VirtualCarnetService(userRepo.Object, new Mock<IFileStorageService>().Object, _paymentRepository.Object);

        // En mora sin autorización -> INACTIVO
        var qrInactivo = await service.VerifyByQrTokenAsync("qr-token-mora-456");
        Assert.Equal("INACTIVO", qrInactivo!.EstadoCarnet);
        Assert.False(qrInactivo.AptoBeneficiosComerciales);

        // En mora CON autorización de entrenamiento -> ACTIVO
        member.AutorizadoEntrenarEnMora = true;
        var qrActivoMora = await service.VerifyByQrTokenAsync("qr-token-mora-456");
        Assert.Equal("ACTIVO", qrActivoMora!.EstadoCarnet);
        Assert.True(qrActivoMora.AptoBeneficiosComerciales);
    }

    [Fact]
    public async Task VerifyByQrTokenAsync_PeriodoQueTerminoYSePagaATiempo_SigueActivo()
    {
        // Se paga mes vencido: antes el carnet se apagaba el día en que terminaba el periodo
        var ayer = Sportify.Domain.Time.ColombiaClock.Today.AddDays(-1);

        Assert.Equal("ACTIVO", await EstadoAsync(MemberWithPeriodEnding(ayer)));
    }

    [Fact]
    public async Task VerifyByQrTokenAsync_CuotaPasadaLaFechaLimite_Inactivo_SalvoQueElMesSeLiquideEnCero()
    {
        var fin = Sportify.Domain.Time.ColombiaClock.Today.AddDays(-40); // La fecha límite cae a lo sumo un mes después
        var member = MemberWithPeriodEnding(fin, dias: 90);
        Assert.Equal("INACTIVO", await EstadoAsync(member));

        var mesDelPeriodo = fin.AddDays(-89 + 45);
        _paymentRepository.Setup(r => r.GetLiquidacionesByUserAsync(4)).ReturnsAsync(
        [
            new LiquidacionMensual { UsuarioId = 4, Anio = mesDelPeriodo.Year, Mes = mesDelPeriodo.Month, MontoLiquidadoCOP = 0m }
        ]);
        Assert.Equal("ACTIVO", await EstadoAsync(member));
    }

    private static Usuario MemberWithPeriodEnding(DateTime fin, int dias = 30) => new()
    {
        Id = 4,
        Nombre = "Mario",
        Apellido = "Miembro",
        Activo = true,
        CarnetQrToken = "qr",
        UsuarioRoles = new List<UsuarioRol> { new() { Rol = new Rol { Nombre = "MIEMBRO" } } },
        Membresias = new List<Membresia>
        {
            new()
            {
                Id = 1,
                Estado = EstadoMembresia.ACTIVA,
                FechaInicio = fin.AddDays(-dias),
                FechaFin = fin,
                PlanMembresia = new PlanMembresia { PrecioCOP = 100_000m, DuracionDias = dias }
            }
        }
    };

    private async Task<string> EstadoAsync(Usuario member)
    {
        member.CarnetQrHuella = VirtualCarnetService.FingerprintOf(member);
        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(r => r.GetByCarnetQrTokenAsync("qr")).ReturnsAsync(member);
        var service = new VirtualCarnetService(userRepo.Object, new Mock<IFileStorageService>().Object, _paymentRepository.Object);
        return (await service.VerifyByQrTokenAsync("qr"))!.EstadoCarnet;
    }

    [Fact]
    public async Task UploadCarnetPhotoAsync_AllowsOnlyOwnerAndAdmin_BlocksCoachAndContadorAndOtherMembers()
    {
        // Firma PNG real: el validador revisa los primeros bytes además de la extensión
        byte[] bytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, .. Encoding.ASCII.GetBytes("fake-png-bytes")];
        var stream = new MemoryStream(bytes);
        IFormFile file = new FormFile(stream, 0, bytes.Length, "archivo", "foto.png")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/png"
        };

        var user = new Usuario { Id = 4, Nombre = "Mario", Apellido = "Miembro", Activo = true };
        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(r => r.GetByIdAsync(4)).ReturnsAsync(user);

        var storageMock = new Mock<IFileStorageService>();
        storageMock.Setup(s => s.SaveFileAsync(It.IsAny<IFormFile>(), "carnet-photos"))
            .ReturnsAsync("foto-guid.png");

        var service = new VirtualCarnetService(userRepo.Object, storageMock.Object, _paymentRepository.Object);

        // Bloqueado para ENTRENADOR, CONTADOR y otro MIEMBRO
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.UploadCarnetPhotoAsync(4, file, requesterUserId: 3, requesterRole: "ENTRENADOR"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.UploadCarnetPhotoAsync(4, file, requesterUserId: 2, requesterRole: "CONTADOR"));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.UploadCarnetPhotoAsync(4, file, requesterUserId: 99, requesterRole: "MIEMBRO"));

        // Permitido para el propio usuario y ADMIN. Con otra foto se genera otro código
        userRepo.Setup(r => r.ReplaceCarnetQrAsync(4, It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync("codigo-nuevo");
        var byOwner = await service.UploadCarnetPhotoAsync(4, file, requesterUserId: 4, requesterRole: "MIEMBRO");
        Assert.True(byOwner.TieneFoto);
        Assert.Equal("codigo-nuevo", byOwner.QrToken);
        Assert.Equal("/api/carnet/verify/codigo-nuevo/photo", byOwner.FotoUrl);

        var byAdmin = await service.UploadCarnetPhotoAsync(4, file, requesterUserId: 1, requesterRole: "ADMIN");
        Assert.True(byAdmin.TieneFoto);
    }

    [Fact]
    public async Task VerifyQr_NoSeGuardaEnCacheYExplicaElCodigoReemplazado()
    {
        var controller = new Sportify.Api.Controllers.VirtualCarnetController(new Mock<IVirtualCarnetService>().Object)
        {
            ControllerContext = new Microsoft.AspNetCore.Mvc.ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var result = Assert.IsType<Microsoft.AspNetCore.Mvc.NotFoundObjectResult>(await controller.VerifyQr("anterior"));

        var problem = Assert.IsType<Microsoft.AspNetCore.Mvc.ProblemDetails>(result.Value);
        Assert.Contains("se reemplazó", problem.Detail);
        Assert.Equal("no-store", controller.Response.Headers.CacheControl.ToString());
    }

    [Fact]
    public async Task GetQrPhoto_PermiteCrossOriginResourcePolicyParaIncrustarImagenEnFrontend()
    {
        var carnetServiceMock = new Mock<IVirtualCarnetService>();
        carnetServiceMock.Setup(s => s.GetPhotoByQrTokenAsync("qr-abc"))
            .ReturnsAsync((new byte[] { 137, 80, 78, 71 }, "image/png", "carnet.png"));

        var controller = new Sportify.Api.Controllers.VirtualCarnetController(carnetServiceMock.Object)
        {
            ControllerContext = new Microsoft.AspNetCore.Mvc.ControllerContext
            {
                HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext()
            }
        };

        var actionResult = await controller.GetQrPhoto("qr-abc");

        Assert.IsType<Microsoft.AspNetCore.Mvc.FileContentResult>(actionResult);
        Assert.Equal("cross-origin", controller.Response.Headers["Cross-Origin-Resource-Policy"].ToString());
        Assert.Equal("no-store", controller.Response.Headers["Cache-Control"].ToString());
    }
}
