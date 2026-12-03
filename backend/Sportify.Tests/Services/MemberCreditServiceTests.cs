using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Sportify.Api.Controllers;
using Sportify.Application.DTOs.Memberships;
using Sportify.Application.DTOs.Payments;
using Sportify.Application.Exceptions;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Domain.Time;

namespace Sportify.Tests.Services;

/// <summary>Saldo a favor: consulta, aplicación a la cuota más antigua y abonos que se quedan sin cuota.</summary>
public class MemberCreditServiceTests
{
    private const int UsuarioId = 4;

    private readonly Mock<IPaymentRepository> _repository = new();
    private readonly List<MovimientoSaldoFavor> _movimientos = [];
    private readonly Usuario _usuario = new() { Id = UsuarioId, Nombre = "Mario", Apellido = "Miembro" };

    public MemberCreditServiceTests()
    {
        _repository.Setup(r => r.GetUserWithFinancialHistoryAsync(UsuarioId)).ReturnsAsync(_usuario);
        _repository.Setup(r => r.GetLiquidacionesByUserAsync(UsuarioId)).ReturnsAsync([]);
        _repository.Setup(r => r.GetMembershipsByUserAsync(UsuarioId)).ReturnsAsync(() => [.. _usuario.Membresias]);
        _repository.Setup(r => r.GetMembresiaByIdAsync(It.IsAny<int>()))
            .ReturnsAsync((int id) => _usuario.Membresias.FirstOrDefault(m => m.Id == id));
        _repository.Setup(r => r.GetCreditMovementsAsync(UsuarioId)).ReturnsAsync(() => [.. _movimientos]);
        _repository.Setup(r => r.GetCreditBalancesAsync(It.IsAny<int?>())).ReturnsAsync(() => _movimientos.Count == 0
            ? []
            : new Dictionary<int, decimal> { [UsuarioId] = _movimientos.Sum(m => m.MontoConSigno) });
        _repository.Setup(r => r.AddCreditMovementAsync(It.IsAny<MovimientoSaldoFavor>()))
            .Callback<MovimientoSaldoFavor>(_movimientos.Add).Returns(Task.CompletedTask);
    }

    private MemberCreditService Service => new(_repository.Object);

    private Membresia AddMembership(int id, EstadoMembresia estado, DateTime fechaFin, decimal abonado = 0m)
    {
        var membresia = new Membresia
        {
            Id = id,
            UsuarioId = UsuarioId,
            Estado = estado,
            FechaInicio = fechaFin.AddDays(-30),
            FechaFin = fechaFin,
            AbonadoPeriodoAbiertoCOP = abonado,
            PlanMembresia = new PlanMembresia { Id = 2, Nombre = "Plan Premium", PrecioCOP = 120_000m, DuracionDias = 30 }
        };
        _usuario.Membresias.Add(membresia);
        return membresia;
    }

    private void AddCredit(decimal monto) => _movimientos.Add(new MovimientoSaldoFavor
    {
        UsuarioId = UsuarioId, Tipo = TipoMovimientoSaldo.GENERADO, MontoCOP = monto, Detalle = "Pago #1"
    });

    [Fact]
    public async Task GetAsync_MuestraElSaldoYLaCuotaALaQueSePuedeAplicar()
    {
        AddMembership(1, EstadoMembresia.ACTIVA, ColombiaClock.Today.AddDays(-3), abonado: 100_000m);
        AddCredit(50_000m);

        var credito = await Service.GetAsync(UsuarioId);

        Assert.Equal(50_000m, credito.SaldoFavorCOP);
        Assert.Equal(20_000m, credito.SaldoCuotaCOP);
        Assert.Equal(20_000m, credito.AplicableCOP);
        Assert.Equal("Plan Premium", credito.Plan);
        Assert.Equal(ColombiaClock.Today.AddDays(-3), credito.PeriodoHasta);
        Assert.Equal("GENERADO", Assert.Single(credito.Movimientos).Tipo);
    }

    [Fact]
    public async Task GetAsync_UsuarioInexistente_RespondeNoEncontrado()
    {
        await Assert.ThrowsAsync<KeyNotFoundException>(() => Service.GetAsync(999));
    }

    [Fact]
    public async Task ApplyAsync_SaldoMenorQueLaCuota_SeAcumulaComoUnAbono()
    {
        var membresia = AddMembership(1, EstadoMembresia.ACTIVA, ColombiaClock.Today.AddDays(-3));
        AddCredit(50_000m);

        var credito = await Service.ApplyAsync(UsuarioId, registradoPorId: 2);

        Assert.Equal(0m, credito.SaldoFavorCOP);
        Assert.Equal(50_000m, membresia.AbonadoPeriodoAbiertoCOP);
        Assert.Equal(ColombiaClock.Today.AddDays(-3), membresia.FechaFin);
        var aplicado = Assert.Single(_movimientos, m => m.Tipo == TipoMovimientoSaldo.APLICADO);
        Assert.Equal((50_000m, (int?)1, (int?)2), (aplicado.MontoCOP, aplicado.MembresiaId, aplicado.RegistradoPorId));
        Assert.StartsWith("Cuota del ", aplicado.Detalle);
        _repository.Verify(r => r.CreateAsync(It.IsAny<Pago>()), Times.Never); // No es un ingreso nuevo
    }

    [Fact]
    public async Task ApplyAsync_SaldoMayorQueLaCuota_LaCubreYConservaElResto()
    {
        var membresia = AddMembership(1, EstadoMembresia.VENCIDA, ColombiaClock.Today.AddDays(-3), abonado: 90_000m);
        AddCredit(100_000m);

        var credito = await Service.ApplyAsync(UsuarioId, registradoPorId: 2);

        Assert.Equal(70_000m, credito.SaldoFavorCOP);
        Assert.Equal(ColombiaClock.Today.AddDays(27), membresia.FechaFin);
        Assert.Equal(0m, membresia.AbonadoPeriodoAbiertoCOP);
        Assert.Equal(EstadoMembresia.ACTIVA, membresia.Estado);
    }

    [Fact]
    public async Task ApplyAsync_SinSaldo_SeRechaza()
    {
        AddMembership(1, EstadoMembresia.ACTIVA, ColombiaClock.Today.AddDays(-3));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Service.ApplyAsync(UsuarioId, registradoPorId: 2));

        Assert.Equal("El deportista no tiene saldo a favor.", ex.Message);
    }

    [Fact]
    public async Task ApplyAsync_MembresiaCanceladaSinCuotas_SeRechazaYElSaldoSeConserva()
    {
        var membresia = AddMembership(1, EstadoMembresia.SUSPENDIDA, ColombiaClock.Today.AddDays(10));
        membresia.FechaCancelacion = ColombiaClock.Now;
        AddCredit(50_000m);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Service.ApplyAsync(UsuarioId, registradoPorId: 2));

        Assert.Single(_movimientos);
    }

    [Fact]
    public async Task ReviewAdvancesAsync_MembresiaReemplazada_PasaSusAbonosASaldoAFavor()
    {
        var vieja = AddMembership(1, EstadoMembresia.VENCIDA, ColombiaClock.Today.AddDays(10), abonado: 35_000m);
        AddMembership(2, EstadoMembresia.ACTIVA, ColombiaClock.Today.AddDays(30));

        await Service.ReviewAdvancesAsync(UsuarioId);

        Assert.Equal(0m, vieja.AbonadoPeriodoAbiertoCOP);
        var movimiento = Assert.Single(_movimientos);
        Assert.Equal((35_000m, (int?)1, (int?)null), (movimiento.MontoCOP, movimiento.MembresiaId, movimiento.PagoId));
        Assert.Equal("Abonos: la membresía ya no tenía cuotas por pagar", movimiento.Detalle);
    }

    [Fact]
    public async Task ReviewAdvancesAsync_AbonosDeUnaCuotaQueSigueAbierta_NoCambian()
    {
        var membresia = AddMembership(1, EstadoMembresia.ACTIVA, ColombiaClock.Today.AddDays(10), abonado: 35_000m);

        await Service.ReviewAdvancesAsync(UsuarioId);

        Assert.Equal(35_000m, membresia.AbonadoPeriodoAbiertoCOP);
        Assert.Empty(_movimientos);
    }

    // ─── Quién lo revisa y cuándo ───

    [Fact]
    public async Task CancelarOReemplazarUnaMembresia_RevisaLosAbonosDelTitular()
    {
        var membresia = AddMembership(1, EstadoMembresia.ACTIVA, ColombiaClock.Today.AddDays(10));
        membresia.Usuario = _usuario;
        var credito = new Mock<IMemberCreditService>();
        var memberships = new Mock<IMembershipRepository>();
        memberships.Setup(r => r.GetByIdWithDetailsAsync(1)).ReturnsAsync(membresia);
        memberships.Setup(r => r.IsActiveMemberAsync(UsuarioId)).ReturnsAsync(true);
        memberships.Setup(r => r.GetPlanByIdAsync(2)).ReturnsAsync(membresia.PlanMembresia);
        memberships.Setup(r => r.AddAsync(It.IsAny<Membresia>())).ReturnsAsync((Membresia m) => m);
        var service = new MembershipService(memberships.Object, creditService: credito.Object);

        await service.CancelOwnMembershipAsync(1, UsuarioId);
        credito.Verify(c => c.ReviewAdvancesAsync(UsuarioId, null), Times.Once);

        await service.CreateMembershipAsync(new CreateMembershipDto { UsuarioId = UsuarioId, PlanMembresiaId = 2, FechaInicio = ColombiaClock.Today });
        credito.Verify(c => c.ReviewAdvancesAsync(UsuarioId, null), Times.Exactly(2));
    }

    [Fact]
    public async Task LiquidarElMes_RevisaLosAbonosDelTitular()
    {
        _usuario.Activo = true;
        AddMembership(1, EstadoMembresia.ACTIVA, ColombiaClock.Today.AddDays(10));
        var credito = new Mock<IMemberCreditService>();
        var billing = new Mock<IAttendanceBillingRepository>();
        billing.Setup(r => r.GetActiveMembersWithMembershipsAsync()).ReturnsAsync([_usuario]);
        billing.Setup(r => r.GetAttendancesByMonthAsync(2026, 11)).ReturnsAsync([]);
        billing.Setup(r => r.UpsertLiquidacionAsync(It.IsAny<LiquidacionMensual>())).ReturnsAsync((LiquidacionMensual l) => l);

        await new AttendanceBillingService(billing.Object, creditService: credito.Object).SettleMonthlyBillingAsync(
            2, new SettleMonthlyAttendanceDto { UsuarioId = UsuarioId, Anio = 2026, Mes = 11, TipoLiquidacion = "MITAD" });

        credito.Verify(c => c.ReviewAdvancesAsync(UsuarioId, 2), Times.Once);
    }

    // ─── Acceso ───

    private static MemberCreditController Controller(Mock<IMemberCreditService> service, int userId, string role) => new(service.Object)
    {
        ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    [new Claim(ClaimTypes.NameIdentifier, userId.ToString()), new Claim(ClaimTypes.Role, role)], "TestAuth"))
            }
        }
    };

    [Fact]
    public async Task Get_ElDeportistaSoloConsultaElSuyo()
    {
        var service = new Mock<IMemberCreditService>();
        service.Setup(s => s.GetAsync(UsuarioId)).ReturnsAsync(new MemberCreditDto { UsuarioId = UsuarioId });

        Assert.IsType<OkObjectResult>(await Controller(service, UsuarioId, "MIEMBRO").Get(UsuarioId));
        Assert.IsType<OkObjectResult>(await Controller(service, 2, "CONTADOR").Get(UsuarioId));
        await Assert.ThrowsAsync<ForbiddenAccessException>(() => Controller(service, 99, "MIEMBRO").Get(UsuarioId));
    }

    [Theory]
    [InlineData(nameof(MemberCreditController.Get), "SUPERADMIN,ADMIN,Admin,CONTADOR,MIEMBRO")]
    [InlineData(nameof(MemberCreditController.Apply), "SUPERADMIN,ADMIN,Admin,CONTADOR")]
    public void Controller_SoloElPersonalAplicaElSaldo(string action, string roles)
    {
        var method = typeof(MemberCreditController).GetMethod(action)!;
        var authorize = method.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true)
            .Concat(typeof(MemberCreditController).GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true))
            .Cast<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>()
            .First();

        Assert.Equal(roles, authorize.Roles);
    }
}
