using Moq;
using Sportify.Application.DTOs.Payments;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Domain.Time;

namespace Sportify.Tests.Services;

/// <summary>Saldo de los abonos parciales y efecto de los pagos aprobados sobre la membresía.</summary>
public class PaymentAbonoRulesTests
{
    private const int MembresiaId = 1;
    private const int UsuarioId = 4;

    private readonly Mock<IPaymentRepository> _repositoryMock = new();
    private readonly PaymentService _service;

    public PaymentAbonoRulesTests()
    {
        _service = new PaymentService(_repositoryMock.Object, new Mock<IFileStorageService>().Object);
        _repositoryMock.Setup(r => r.CreateAsync(It.IsAny<Pago>())).ReturnsAsync((Pago p) => p);
        _repositoryMock.Setup(r => r.GetLiquidacionesByUserAsync(UsuarioId)).ReturnsAsync(new List<LiquidacionMensual>());
        _repositoryMock.Setup(r => r.UserExistsAsync(UsuarioId)).ReturnsAsync(true);
    }

    private static Membresia BuildMembership(EstadoMembresia estado, DateTime fechaFin) => new()
    {
        Id = MembresiaId,
        UsuarioId = UsuarioId,
        Estado = estado,
        FechaInicio = fechaFin.AddDays(-30),
        FechaFin = fechaFin,
        PlanMembresia = new PlanMembresia { Id = 2, Nombre = "Plan Premium", PrecioCOP = 120_000m, DuracionDias = 30 }
    };

    private static Pago Abono(int id, decimal monto, EstadoPago estado, DateTime? aprobadoEn = null) => new()
    {
        Id = id,
        UsuarioId = UsuarioId,
        MembresiaId = MembresiaId,
        TipoPago = TipoPago.ABONO_PARCIAL,
        MontoCOP = monto,
        Estado = estado,
        FechaPago = aprobadoEn ?? ColombiaClock.Now,
        FechaAprobacion = aprobadoEn
    };

    private void SetupMembershipPayments(params Pago[] pagos) =>
        _repositoryMock.Setup(r => r.GetPaymentsByMembershipAsync(MembresiaId)).ReturnsAsync(pagos.ToList());

    [Fact]
    public async Task ApproveAsync_AbonoPequenoTrasUnaMensualidadPagada_NoExtiendeLaMembresia()
    {
        // Caso de la prueba: con la mensualidad del mes ya aprobada, un abono de 1.000 COP sumaba 121.000 >= 120.000
        // y la membresía ganaba otros 30 días
        var membresia = BuildMembership(EstadoMembresia.ACTIVA, ColombiaClock.Now.AddDays(20));
        var finAntes = membresia.FechaFin;
        var mensualidad = new Pago
        {
            Id = 1, UsuarioId = UsuarioId, MembresiaId = MembresiaId, TipoPago = TipoPago.MENSUALIDAD_TOTAL,
            MontoCOP = 120_000m, Estado = EstadoPago.APROBADO, FechaAprobacion = ColombiaClock.Now.AddDays(-10)
        };
        var abono = Abono(2, 1_000m, EstadoPago.PENDIENTE);
        abono.Membresia = membresia;
        SetupMembershipPayments(mensualidad, abono);
        _repositoryMock.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(abono);

        var result = await _service.ApproveAsync(pagoId: 2, aprobadorId: 2);

        Assert.Equal("APROBADO", result.Estado);
        Assert.Equal(finAntes, membresia.FechaFin);
    }

    [Fact]
    public async Task ApproveAsync_AbonosQueCompletanElPeriodo_RenuevanUnaSolaVez()
    {
        var membresia = BuildMembership(EstadoMembresia.ACTIVA, ColombiaClock.Now.AddDays(5));
        var finAntes = membresia.FechaFin;
        var primero = Abono(1, 60_000m, EstadoPago.APROBADO, ColombiaClock.Now.AddMinutes(-30));
        var segundo = Abono(2, 60_000m, EstadoPago.PENDIENTE);
        segundo.Membresia = membresia;
        SetupMembershipPayments(primero, segundo);
        _repositoryMock.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(segundo);

        await _service.ApproveAsync(pagoId: 2, aprobadorId: 2);
        Assert.Equal(finAntes.AddDays(30), membresia.FechaFin);

        // El siguiente abono abre un periodo nuevo: 1.000 COP no alcanzan para otra renovación
        var tercero = Abono(3, 1_000m, EstadoPago.PENDIENTE);
        tercero.Membresia = membresia;
        SetupMembershipPayments(primero, segundo, tercero);
        _repositoryMock.Setup(r => r.GetByIdAsync(3)).ReturnsAsync(tercero);

        await _service.ApproveAsync(pagoId: 3, aprobadorId: 2);
        Assert.Equal(finAntes.AddDays(30), membresia.FechaFin);
    }

    [Fact]
    public async Task CreateAsync_AbonoQueSuperaElSaldoPendienteDelPeriodo_SeRechaza()
    {
        // Caso de la prueba: un abono de 120.000 COP se aceptó encima de uno ya aprobado
        _repositoryMock.Setup(r => r.GetMembresiaByIdAsync(MembresiaId))
            .ReturnsAsync(BuildMembership(EstadoMembresia.ACTIVA, ColombiaClock.Now.AddDays(20)));
        SetupMembershipPayments(
            Abono(1, 60_000m, EstadoPago.APROBADO, ColombiaClock.Now.AddMinutes(-30)),
            Abono(2, 30_000m, EstadoPago.PENDIENTE));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(UsuarioId,
            new CreatePaymentDto { MembresiaId = MembresiaId, TipoPago = TipoPago.ABONO_PARCIAL, MontoCOP = 120_000m }));
        Assert.Contains("30.000", ex.Message.Replace(',', '.'));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(UsuarioId,
            new CreatePaymentDto { MembresiaId = MembresiaId, TipoPago = TipoPago.ABONO_PARCIAL, MontoCOP = 30_001m }));
        _repositoryMock.Verify(r => r.CreateAsync(It.IsAny<Pago>()), Times.Never);

        var created = await _service.CreateAsync(UsuarioId,
            new CreatePaymentDto { MembresiaId = MembresiaId, TipoPago = TipoPago.ABONO_PARCIAL, MontoCOP = 30_000m });
        Assert.Equal("PENDIENTE", created.Estado);
    }

    [Fact]
    public async Task CreateAsync_PeriodoCubiertoConAbonos_PermiteAbonarAlPeriodoSiguiente()
    {
        _repositoryMock.Setup(r => r.GetMembresiaByIdAsync(MembresiaId))
            .ReturnsAsync(BuildMembership(EstadoMembresia.ACTIVA, ColombiaClock.Now.AddDays(20)));
        SetupMembershipPayments(
            Abono(1, 60_000m, EstadoPago.APROBADO, ColombiaClock.Now.AddMinutes(-60)),
            Abono(2, 60_000m, EstadoPago.APROBADO, ColombiaClock.Now.AddMinutes(-30)),
            Abono(3, 50_000m, EstadoPago.RECHAZADO));

        var created = await _service.CreateAsync(UsuarioId,
            new CreatePaymentDto { MembresiaId = MembresiaId, TipoPago = TipoPago.ABONO_PARCIAL, MontoCOP = 120_000m });

        Assert.Equal(120_000m, created.MontoCOP);
    }

    [Fact]
    public async Task ManualRegisterAsync_MensualidadSobreMembresiaVencida_ReiniciaLasFechasYLaActiva()
    {
        // Caso de la prueba: el pago manual dejaba FechaFin en el pasado y el carnet seguía INACTIVO
        var membresia = BuildMembership(EstadoMembresia.VENCIDA, ColombiaClock.Now.AddDays(-5));
        _repositoryMock.Setup(r => r.GetMembresiaByIdAsync(MembresiaId)).ReturnsAsync(membresia);
        SetupMembershipPayments();
        var antes = ColombiaClock.Now;

        var result = await _service.ManualRegisterAsync(aprobadorId: 2, new ManualPaymentDto
        {
            UsuarioId = UsuarioId,
            MembresiaId = MembresiaId,
            TipoPago = TipoPago.MENSUALIDAD_TOTAL,
            MontoCOP = 120_000m
        });

        Assert.Equal("APROBADO", result.Estado);
        Assert.Equal(EstadoMembresia.ACTIVA, membresia.Estado);
        Assert.True(membresia.FechaInicio >= antes.AddSeconds(-1));
        Assert.True(membresia.FechaFin >= antes.AddDays(30).AddSeconds(-1));
        _repositoryMock.Verify(r => r.UpdateMembresiaAsync(membresia), Times.Once);
    }

    [Fact]
    public async Task ManualRegisterAsync_AbonoQueNoCompletaElPeriodo_NoModificaLaMembresia()
    {
        var membresia = BuildMembership(EstadoMembresia.ACTIVA, ColombiaClock.Now.AddDays(10));
        var finAntes = membresia.FechaFin;
        _repositoryMock.Setup(r => r.GetMembresiaByIdAsync(MembresiaId)).ReturnsAsync(membresia);
        SetupMembershipPayments();

        await _service.ManualRegisterAsync(aprobadorId: 2, new ManualPaymentDto
        {
            UsuarioId = UsuarioId,
            MembresiaId = MembresiaId,
            TipoPago = TipoPago.ABONO_PARCIAL,
            MontoCOP = 50_000m
        });

        Assert.Equal(finAntes, membresia.FechaFin);
        _repositoryMock.Verify(r => r.UpdateMembresiaAsync(It.IsAny<Membresia>()), Times.Never);
    }

    [Fact]
    public void ComputeOpenPeriodCredit_UsaLaObligacionDelMesDeCadaAbonoEIgnoraLosDemasPagos()
    {
        var pagos = new List<Pago>
        {
            Abono(3, 40_000m, EstadoPago.APROBADO, new DateTime(2026, 11, 3)),
            Abono(1, 70_000m, EstadoPago.APROBADO, new DateTime(2026, 10, 5)),
            Abono(2, 30_000m, EstadoPago.APROBADO, new DateTime(2026, 10, 20)),
            Abono(4, 10_000m, EstadoPago.RECHAZADO, new DateTime(2026, 11, 4)),
            Abono(5, 10_000m, EstadoPago.PENDIENTE),
            new() { Id = 6, TipoPago = TipoPago.MENSUALIDAD_TOTAL, MontoCOP = 100_000m, Estado = EstadoPago.APROBADO, FechaAprobacion = new DateTime(2026, 10, 1) }
        };

        // Octubre se liquidó en 100.000 y noviembre (medio mes) en 50.000
        var credito = PaymentService.ComputeOpenPeriodCredit(pagos, fecha => fecha.Month == 10 ? 100_000m : 50_000m);

        // 70.000 + 30.000 cierran octubre; queda abierto noviembre con 40.000
        Assert.Equal(40_000m, credito);
    }
}
