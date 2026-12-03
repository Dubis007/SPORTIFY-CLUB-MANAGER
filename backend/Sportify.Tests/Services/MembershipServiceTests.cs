using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Sportify.Api.Controllers;
using Sportify.Application.DTOs.Memberships;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Domain.Time;

namespace Sportify.Tests.Services;

public class MembershipServiceTests
{
    [Fact]
    public async Task CreateMembershipAsync_ValidRequest_ComputesEndDateFromPlanDuration()
    {
        var startDate = new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc);
        var plan = new PlanMembresia { Id = 2, Nombre = "Plan Mensual", DuracionDias = 30, PrecioCOP = 120000m };

        var mockRepo = new Mock<IMembershipRepository>();
        mockRepo.Setup(r => r.IsActiveMemberAsync(4)).ReturnsAsync(true);
        mockRepo.Setup(r => r.HasActiveOrPendingMembershipAsync(4)).ReturnsAsync(false);
        mockRepo.Setup(r => r.GetPlanByIdAsync(2)).ReturnsAsync(plan);
        mockRepo.Setup(r => r.AddAsync(It.IsAny<Membresia>()))
            .ReturnsAsync((Membresia m) =>
            {
                m.Id = 50;
                m.Usuario = new Usuario { Nombre = "Mario", Apellido = "Gómez" };
                m.PlanMembresia = plan;
                return m;
            });

        var service = new MembershipService(mockRepo.Object);
        var result = await service.CreateMembershipAsync(new CreateMembershipDto
        {
            UsuarioId = 4,
            PlanMembresiaId = 2,
            FechaInicio = startDate.AddHours(15) // La hora y la zona del ISO no cuentan
        });

        Assert.Equal(50, result.Id);
        Assert.Equal("ACTIVA", result.Estado);
        Assert.Equal(startDate, result.FechaInicio);
        Assert.Equal(DateTimeKind.Unspecified, result.FechaInicio.Kind);
        Assert.Equal(startDate.AddDays(30), result.FechaFin);
    }

    [Fact]
    public async Task CreateMembershipAsync_DuplicateActiveOrPendingMembership_ThrowsInvalidOperationException()
    {
        var mockRepo = new Mock<IMembershipRepository>();
        mockRepo.Setup(r => r.IsActiveMemberAsync(4)).ReturnsAsync(true);
        mockRepo.Setup(r => r.HasActiveOrPendingMembershipAsync(4)).ReturnsAsync(true);

        var service = new MembershipService(mockRepo.Object);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateMembershipAsync(new CreateMembershipDto
            {
                UsuarioId = 4,
                PlanMembresiaId = 2,
                FechaInicio = DateTime.UtcNow
            }));
    }

    [Fact]
    public async Task CreateMembershipAsync_PlanDesactivado_NoSeAsigna()
    {
        var mockRepo = new Mock<IMembershipRepository>();
        mockRepo.Setup(r => r.IsActiveMemberAsync(4)).ReturnsAsync(true);
        mockRepo.Setup(r => r.GetPlanByIdAsync(3)).ReturnsAsync(
            new PlanMembresia { Id = 3, Nombre = "Plan Viejo", DuracionDias = 30, Activo = false });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => new MembershipService(mockRepo.Object)
            .CreateMembershipAsync(new CreateMembershipDto { UsuarioId = 4, PlanMembresiaId = 3, FechaInicio = ColombiaClock.Today }));

        Assert.Contains("'Plan Viejo' está desactivado", ex.Message);
        mockRepo.Verify(r => r.AddAsync(It.IsAny<Membresia>()), Times.Never);
    }

    [Fact]
    public async Task CreateMembershipAsync_QuienNoEsDeportistaActivo_NoRecibeMembresia()
    {
        var mockRepo = new Mock<IMembershipRepository>();
        mockRepo.Setup(r => r.GetPlanByIdAsync(2)).ReturnsAsync(new PlanMembresia { Id = 2, DuracionDias = 30 });

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => new MembershipService(mockRepo.Object)
            .CreateMembershipAsync(new CreateMembershipDto { UsuarioId = 3, PlanMembresiaId = 2, FechaInicio = ColombiaClock.Today }));

        Assert.Contains("deportistas activos", ex.Message);
        mockRepo.Verify(r => r.AddAsync(It.IsAny<Membresia>()), Times.Never);
    }

    [Theory]
    [InlineData("1990-01-01")]
    [InlineData("2019-12-31")]
    [InlineData("2099-01-01")]
    [InlineData("0001-01-01")]
    public async Task CreateMembershipAsync_ConElAnioMalEscrito_SeRechaza(string inicio)
    {
        var mockRepo = new Mock<IMembershipRepository>();
        mockRepo.Setup(r => r.IsActiveMemberAsync(4)).ReturnsAsync(true);
        mockRepo.Setup(r => r.GetPlanByIdAsync(2)).ReturnsAsync(new PlanMembresia { Id = 2, DuracionDias = 30 });

        var ex = await Assert.ThrowsAsync<ArgumentException>(() => new MembershipService(mockRepo.Object)
            .CreateMembershipAsync(new CreateMembershipDto
            {
                UsuarioId = 4,
                PlanMembresiaId = 2,
                FechaInicio = DateTime.Parse(inicio, CultureInfo.InvariantCulture)
            }));

        Assert.Contains("01/01/2020", ex.Message);
        mockRepo.Verify(r => r.AddAsync(It.IsAny<Membresia>()), Times.Never);
    }

    [Fact]
    public async Task UpdateMembershipStatusAsync_ValidId_UpdatesStatus()
    {
        var entity = new Membresia
        {
            Id = 10,
            UsuarioId = 4,
            PlanMembresiaId = 2,
            Estado = EstadoMembresia.ACTIVA,
            Usuario = new Usuario { Nombre = "Mario", Apellido = "Gómez" },
            PlanMembresia = new PlanMembresia { Nombre = "Plan Mensual" }
        };

        var mockRepo = new Mock<IMembershipRepository>();
        mockRepo.Setup(r => r.GetByIdWithDetailsAsync(10)).ReturnsAsync(entity);

        var service = new MembershipService(mockRepo.Object);
        var updated = await service.UpdateMembershipStatusAsync(10, new UpdateMembershipStatusDto
        {
            Estado = EstadoMembresia.SUSPENDIDA
        });

        Assert.Equal("SUSPENDIDA", updated.Estado);
        Assert.NotNull(entity.FechaCancelacion);
        mockRepo.Verify(r => r.UpdateAsync(entity), Times.Once);
    }

    [Theory]
    [InlineData(EstadoMembresia.ACTIVA)]
    [InlineData(EstadoMembresia.PENDIENTE)]
    [InlineData(EstadoMembresia.VENCIDA)]
    public async Task UpdateMembershipStatusAsync_Cancelada_NoSePuedeReactivar(EstadoMembresia destino)
    {
        var entity = BuildMembership(id: 10, usuarioId: 4, EstadoMembresia.SUSPENDIDA);
        entity.FechaCancelacion = new DateTime(2026, 10, 20);
        var mockRepo = new Mock<IMembershipRepository>();
        mockRepo.Setup(r => r.GetByIdWithDetailsAsync(10)).ReturnsAsync(entity);

        var service = new MembershipService(mockRepo.Object);
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpdateMembershipStatusAsync(10, new UpdateMembershipStatusDto { Estado = destino }));

        Assert.Contains("membresía nueva", ex.Message);
        Assert.Equal(EstadoMembresia.SUSPENDIDA, entity.Estado);
        Assert.Equal(new DateTime(2026, 10, 20), entity.FechaCancelacion);
        mockRepo.Verify(r => r.UpdateAsync(It.IsAny<Membresia>()), Times.Never);
    }

    [Fact]
    public async Task UpdateMembershipStatusAsync_CanceladaQueSigueCancelada_NoCambiaNada()
    {
        // Las canceladas antiguas toman como fecha de corte la de su último cambio: volver a guardarlas la movería
        var entity = BuildMembership(id: 10, usuarioId: 4, EstadoMembresia.SUSPENDIDA);
        entity.FechaCancelacion = null;
        entity.ActualizadoEn = new DateTime(2026, 10, 20);
        var mockRepo = new Mock<IMembershipRepository>();
        mockRepo.Setup(r => r.GetByIdWithDetailsAsync(10)).ReturnsAsync(entity);

        var service = new MembershipService(mockRepo.Object);
        await service.UpdateMembershipStatusAsync(10, new UpdateMembershipStatusDto { Estado = EstadoMembresia.SUSPENDIDA });

        Assert.Equal(new DateTime(2026, 10, 20), entity.ActualizadoEn);
        mockRepo.Verify(r => r.UpdateAsync(It.IsAny<Membresia>()), Times.Never);
    }

    [Fact]
    public async Task UpdateMembershipStatusAsync_EstadoDesconocido_SeRechaza()
    {
        // El JSON también admite el estado como número: {"estado": 99}
        var entity = BuildMembership(id: 10, usuarioId: 4, EstadoMembresia.ACTIVA);
        var mockRepo = new Mock<IMembershipRepository>();
        mockRepo.Setup(r => r.GetByIdWithDetailsAsync(10)).ReturnsAsync(entity);

        var service = new MembershipService(mockRepo.Object);
        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.UpdateMembershipStatusAsync(10, new UpdateMembershipStatusDto { Estado = (EstadoMembresia)99 }));

        Assert.Equal(EstadoMembresia.ACTIVA, entity.Estado);
        mockRepo.Verify(r => r.UpdateAsync(It.IsAny<Membresia>()), Times.Never);
    }

    private static Membresia BuildMembership(int id, int usuarioId, EstadoMembresia estado) => new()
    {
        Id = id,
        UsuarioId = usuarioId,
        PlanMembresiaId = 2,
        Estado = estado,
        FechaInicio = ColombiaClock.Today.AddDays(-5),
        FechaFin = ColombiaClock.Today.AddDays(25),
        Usuario = new Usuario { Id = usuarioId, Nombre = "Mario", Apellido = "Gómez" },
        PlanMembresia = new PlanMembresia { Nombre = "Plan Mensual", PrecioCOP = 120_000m, DuracionDias = 30 }
    };

    [Theory]
    [InlineData(EstadoMembresia.ACTIVA)]
    [InlineData(EstadoMembresia.PENDIENTE)]
    public async Task CancelOwnMembershipAsync_TitularConMembresiaVigente_LaDejaSuspendida(EstadoMembresia estadoInicial)
    {
        var entity = BuildMembership(id: 10, usuarioId: 4, estadoInicial);
        var mockRepo = new Mock<IMembershipRepository>();
        mockRepo.Setup(r => r.GetByIdWithDetailsAsync(10)).ReturnsAsync(entity);

        var service = new MembershipService(mockRepo.Object);
        var antes = Sportify.Domain.Time.ColombiaClock.Now.AddSeconds(-1);
        var result = await service.CancelOwnMembershipAsync(membershipId: 10, userId: 4);

        Assert.Equal("SUSPENDIDA", result.Estado);
        Assert.Equal(EstadoMembresia.SUSPENDIDA, entity.Estado);
        // Desde ese momento su mora deja de crecer
        Assert.NotNull(entity.FechaCancelacion);
        Assert.True(entity.FechaCancelacion >= antes);
        mockRepo.Verify(r => r.UpdateAsync(entity), Times.Once);
    }

    [Fact]
    public async Task CancelOwnMembershipAsync_MembresiaDeOtroSocio_RespondeNoEncontradaYNoModifica()
    {
        var entity = BuildMembership(id: 10, usuarioId: 99, EstadoMembresia.ACTIVA);
        var mockRepo = new Mock<IMembershipRepository>();
        mockRepo.Setup(r => r.GetByIdWithDetailsAsync(10)).ReturnsAsync(entity);

        var service = new MembershipService(mockRepo.Object);

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.CancelOwnMembershipAsync(membershipId: 10, userId: 4));

        Assert.Equal(EstadoMembresia.ACTIVA, entity.Estado);
        mockRepo.Verify(r => r.UpdateAsync(It.IsAny<Membresia>()), Times.Never);
    }

    [Theory]
    [InlineData(EstadoMembresia.SUSPENDIDA)]
    [InlineData(EstadoMembresia.VENCIDA)]
    public async Task CancelOwnMembershipAsync_MembresiaNoVigente_LanzaInvalidOperation(EstadoMembresia estadoInicial)
    {
        var entity = BuildMembership(id: 10, usuarioId: 4, estadoInicial);
        var mockRepo = new Mock<IMembershipRepository>();
        mockRepo.Setup(r => r.GetByIdWithDetailsAsync(10)).ReturnsAsync(entity);

        var service = new MembershipService(mockRepo.Object);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CancelOwnMembershipAsync(membershipId: 10, userId: 4));

        mockRepo.Verify(r => r.UpdateAsync(It.IsAny<Membresia>()), Times.Never);
    }

    [Fact]
    public async Task HardDeleteByAdminAsync_PhysicallyDeletesMembershipAndRecordsAuditLog()
    {
        var entity = BuildMembership(id: 10, usuarioId: 4, EstadoMembresia.ACTIVA);
        var mockRepo = new Mock<IMembershipRepository>();
        mockRepo.Setup(r => r.GetByIdWithDetailsAsync(10)).ReturnsAsync(entity);

        var mockAudit = new Mock<IAuditLogService>();
        var service = new MembershipService(mockRepo.Object, mockAudit.Object);

        var deleted = await service.HardDeleteByAdminAsync(10, adminUserId: 1, adminEmail: "admin@sportify.com");

        Assert.True(deleted);
        mockRepo.Verify(r => r.HardDeleteAsync(entity), Times.Once);
        mockAudit.Verify(a => a.RecordAsync(It.Is<Sportify.Application.DTOs.Audit.CreateAuditLogDto>(
            log => log.Accion == "HARD_DELETE" && log.Entidad == "Membresia" && log.EntidadId == "10")), Times.Once);
    }

    [Fact]
    public async Task HardDeleteByAdminAsync_ConCuotaVencida_RechazaConMontoPendienteYNoBorra()
    {
        var hoy = ColombiaClock.Today;
        var entity = BuildMembership(id: 10, usuarioId: 4, EstadoMembresia.ACTIVA);
        entity.FechaInicio = hoy.AddDays(-90);
        entity.FechaFin = hoy.AddDays(-60);
        var mockRepo = new Mock<IMembershipRepository>();
        mockRepo.Setup(r => r.GetByIdWithDetailsAsync(10)).ReturnsAsync(entity);
        mockRepo.Setup(r => r.GetByUserIdWithDetailsAsync(4)).ReturnsAsync([entity]);

        var service = new MembershipService(mockRepo.Object);
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.HardDeleteByAdminAsync(10, adminUserId: 1, adminEmail: "admin@sportify.com"));

        Assert.Contains("COP", ex.Message);
        Assert.Contains("Desactivar", ex.Message);
        mockRepo.Verify(r => r.HardDeleteAsync(It.IsAny<Membresia>()), Times.Never);

        var check = await service.GetDeleteCheckAsync(10);
        Assert.NotNull(check);
        Assert.False(check!.PuedeEliminarse);
        Assert.True(check.CuotasVencidas >= 1);
        Assert.True(check.MontoPendienteCOP >= 120_000m);
    }

    [Fact]
    public async Task HardDeleteByAdminAsync_ConCuotaPorPagarSinVencer_RechazaConMontoPendiente()
    {
        var hoy = ColombiaClock.Today;
        var entity = BuildMembership(id: 11, usuarioId: 4, EstadoMembresia.ACTIVA);
        entity.FechaInicio = hoy.AddDays(-31);
        entity.FechaFin = hoy.AddDays(-1);
        var mockRepo = new Mock<IMembershipRepository>();
        mockRepo.Setup(r => r.GetByIdWithDetailsAsync(11)).ReturnsAsync(entity);
        mockRepo.Setup(r => r.GetByUserIdWithDetailsAsync(4)).ReturnsAsync([entity]);

        var service = new MembershipService(mockRepo.Object);
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.HardDeleteByAdminAsync(11, adminUserId: 1, adminEmail: "admin@sportify.com"));

        Assert.Contains("$120.000 COP", ex.Message);
        mockRepo.Verify(r => r.HardDeleteAsync(It.IsAny<Membresia>()), Times.Never);
    }

    [Fact]
    public async Task HardDeleteByAdminAsync_ConPagoPendienteDeRevision_RechazaYNoBorra()
    {
        var entity = BuildMembership(id: 12, usuarioId: 4, EstadoMembresia.ACTIVA);
        var mockRepo = new Mock<IMembershipRepository>();
        mockRepo.Setup(r => r.GetByIdWithDetailsAsync(12)).ReturnsAsync(entity);
        mockRepo.Setup(r => r.GetByUserIdWithDetailsAsync(4)).ReturnsAsync([entity]);
        mockRepo.Setup(r => r.GetPaymentsForMembershipsAsync(It.IsAny<IEnumerable<int>>())).ReturnsAsync(
        [
            new Pago { Id = 55, UsuarioId = 4, MembresiaId = 12, MontoCOP = 60_000m, Estado = EstadoPago.PENDIENTE }
        ]);

        var service = new MembershipService(mockRepo.Object);
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.HardDeleteByAdminAsync(12, adminUserId: 1, adminEmail: "admin@sportify.com"));

        Assert.Contains("1 pago(s) pendiente(s) de revisión", ex.Message);
        mockRepo.Verify(r => r.HardDeleteAsync(It.IsAny<Membresia>()), Times.Never);
    }

    [Fact]
    public async Task HardDeleteByAdminAsync_ConSaldoFavorUsadoEnOtraMembresia_RechazaYNoBorra()
    {
        var entity = BuildMembership(id: 13, usuarioId: 4, EstadoMembresia.SUSPENDIDA);
        entity.FechaCancelacion = ColombiaClock.Today;
        var mockRepo = new Mock<IMembershipRepository>();
        mockRepo.Setup(r => r.GetByIdWithDetailsAsync(13)).ReturnsAsync(entity);
        mockRepo.Setup(r => r.GetByUserIdWithDetailsAsync(4)).ReturnsAsync([entity]);
        mockRepo.Setup(r => r.GetCreditMovementsByUsersAsync(It.IsAny<IEnumerable<int>>())).ReturnsAsync(
        [
            new MovimientoSaldoFavor { Id = 1, UsuarioId = 4, MembresiaId = 13, Tipo = TipoMovimientoSaldo.GENERADO, MontoCOP = 50_000m },
            new MovimientoSaldoFavor { Id = 2, UsuarioId = 4, MembresiaId = 14, Tipo = TipoMovimientoSaldo.APLICADO, MontoCOP = 50_000m }
        ]);

        var service = new MembershipService(mockRepo.Object);
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.HardDeleteByAdminAsync(13, adminUserId: 1, adminEmail: "admin@sportify.com"));

        Assert.Contains("saldo a favor", ex.Message);
        mockRepo.Verify(r => r.HardDeleteAsync(It.IsAny<Membresia>()), Times.Never);
    }

    [Fact]
    public async Task GetAllMembershipsAsync_IncluyePuedeEliminarseYMontoPendienteEnCadaElemento()
    {
        var hoy = ColombiaClock.Today;
        var alDia = BuildMembership(id: 20, usuarioId: 4, EstadoMembresia.ACTIVA);
        var conDeuda = BuildMembership(id: 21, usuarioId: 5, EstadoMembresia.ACTIVA);
        conDeuda.FechaInicio = hoy.AddDays(-31);
        conDeuda.FechaFin = hoy.AddDays(-1);

        var mockRepo = new Mock<IMembershipRepository>();
        mockRepo.Setup(r => r.GetAllWithDetailsAsync()).ReturnsAsync([alDia, conDeuda]);

        var lista = (await new MembershipService(mockRepo.Object).GetAllMembershipsAsync()).ToList();

        var dtoAlDia = Assert.Single(lista, m => m.Id == 20);
        Assert.True(dtoAlDia.PuedeEliminarse);
        Assert.Equal(0m, dtoAlDia.MontoPendienteCOP);
        Assert.Null(dtoAlDia.MotivoNoEliminable);

        var dtoConDeuda = Assert.Single(lista, m => m.Id == 21);
        Assert.False(dtoConDeuda.PuedeEliminarse);
        Assert.Equal(120_000m, dtoConDeuda.MontoPendienteCOP);
        Assert.Contains("$120.000 COP", dtoConDeuda.MotivoNoEliminable);
    }

    [Fact]
    public async Task MembershipsController_DeleteYDeleteCheck_RespondenProblemDetailsYDiagnostico()
    {
        var mockService = new Mock<IMembershipService>();
        mockService.Setup(s => s.HardDeleteByAdminAsync(10, 1, "admin@sportify.com"))
            .ThrowsAsync(new InvalidOperationException("No se puede eliminar la membresía porque tiene un saldo pendiente de $120.000 COP."));
        mockService.Setup(s => s.GetDeleteCheckAsync(10)).ReturnsAsync(new MembershipDeleteCheckDto
        {
            MembresiaId = 10,
            PuedeEliminarse = false,
            MontoPendienteCOP = 120_000m,
            Motivo = "Tiene saldo pendiente."
        });

        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, "1"),
                new Claim(ClaimTypes.Email, "admin@sportify.com"),
                new Claim(ClaimTypes.Role, "ADMIN")
            ], "TestAuth"))
        };
        httpContext.Request.Path = "/api/memberships/10";
        var controller = new MembershipsController(mockService.Object)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };

        var deleteResult = Assert.IsType<BadRequestObjectResult>(await controller.Delete(10));
        var problem = Assert.IsType<ProblemDetails>(deleteResult.Value);
        Assert.Equal(400, problem.Status);
        Assert.Contains("$120.000 COP", problem.Detail);

        var checkResult = Assert.IsType<OkObjectResult>(await controller.GetDeleteCheck(10));
        var checkDto = Assert.IsType<MembershipDeleteCheckDto>(checkResult.Value);
        Assert.False(checkDto.PuedeEliminarse);
        Assert.Equal(120_000m, checkDto.MontoPendienteCOP);
    }

    [Fact]
    public async Task CreateMembershipAsync_GuardaPrecioYDuracionPactados_YEditarPlanNoAlteraCuotasExistentes()
    {
        var plan = new PlanMembresia { Id = 2, Nombre = "Mensual", PrecioCOP = 120_000m, DuracionDias = 30, Activo = true };
        Membresia? guardada = null;

        var mockRepo = new Mock<IMembershipRepository>();
        mockRepo.Setup(r => r.IsActiveMemberAsync(4)).ReturnsAsync(true);
        mockRepo.Setup(r => r.HasActiveOrPendingMembershipAsync(4)).ReturnsAsync(false);
        mockRepo.Setup(r => r.GetPlanByIdAsync(2)).ReturnsAsync(plan);
        mockRepo.Setup(r => r.AddAsync(It.IsAny<Membresia>())).ReturnsAsync((Membresia m) =>
        {
            m.Id = 50;
            m.PlanMembresia = plan;
            guardada = m;
            return m;
        });

        var hoy = ColombiaClock.Today;
        var service = new MembershipService(mockRepo.Object);
        await service.CreateMembershipAsync(new CreateMembershipDto
        {
            UsuarioId = 4,
            PlanMembresiaId = 2,
            FechaInicio = hoy.AddDays(-65)
        });

        Assert.NotNull(guardada);
        Assert.Equal(120_000m, guardada!.PrecioPactadoCOP);
        Assert.Equal(30, guardada.DuracionDiasPactada);

        // El administrador sube el plan a $180.000 y cambia duración a 60 días después de asignada la membresía
        plan.PrecioCOP = 180_000m;
        plan.DuracionDias = 60;

        Assert.Equal(120_000m, Sportify.Domain.Rules.MembershipDebtRules.PlanPrice(guardada));
        Assert.Equal(30, Sportify.Domain.Rules.MembershipDebtRules.PeriodDays(guardada));

        var deuda = Sportify.Domain.Rules.MembershipDebtRules.Evaluate(
            guardada, [guardada], [], [], hoy);
        Assert.Equal(120_000m, deuda.ValorCuotaCOP);
    }
}
