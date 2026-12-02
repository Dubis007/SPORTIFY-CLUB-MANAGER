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
    private readonly List<MovimientoSaldoFavor> _movimientos = [];
    private readonly PaymentService _service;

    public PaymentAbonoRulesTests()
    {
        _service = new PaymentService(_repositoryMock.Object, new Mock<IFileStorageService>().Object);
        _repositoryMock.Setup(r => r.CreateAsync(It.IsAny<Pago>())).ReturnsAsync((Pago p) => p);
        _repositoryMock.Setup(r => r.GetLiquidacionesByUserAsync(UsuarioId)).ReturnsAsync(new List<LiquidacionMensual>());
        _repositoryMock.Setup(r => r.GetMembershipsByUserAsync(UsuarioId)).ReturnsAsync(new List<Membresia>());
        _repositoryMock.Setup(r => r.UserExistsAsync(UsuarioId)).ReturnsAsync(true);
        _repositoryMock.Setup(r => r.AddCreditMovementAsync(It.IsAny<MovimientoSaldoFavor>()))
            .Callback<MovimientoSaldoFavor>(_movimientos.Add).Returns(Task.CompletedTask);
    }

    private static Membresia BuildMembership(EstadoMembresia estado, DateTime fechaFin, decimal abonado = 0m) => new()
    {
        Id = MembresiaId,
        UsuarioId = UsuarioId,
        Estado = estado,
        FechaInicio = fechaFin.AddDays(-30),
        FechaFin = fechaFin,
        AbonadoPeriodoAbiertoCOP = abonado,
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

    private async Task<PaymentDto> ApproveAsync(Pago pago, Membresia membresia)
    {
        pago.Membresia = membresia;
        pago.Comprobante ??= new ComprobantePago
        {
            PagoId = pago.Id,
            RutaArchivo = $"receipts/abono-{pago.Id}.pdf",
            NombreArchivo = $"abono-{pago.Id}.pdf",
            TipoMime = "application/pdf",
            TamanoBytes = 512
        };
        _repositoryMock.Setup(r => r.GetByIdAsync(pago.Id)).ReturnsAsync(pago);
        return await _service.ApproveAsync(pagoId: pago.Id, aprobadorId: 2);
    }

    [Fact]
    public async Task ApproveAsync_AbonoPequenoTrasUnaMensualidadPagada_NoExtiendeLaMembresia()
    {
        // Caso de la prueba del 23 de noviembre: con la mensualidad del mes ya aprobada, un abono de 1.000 COP
        // sumaba 121.000 >= 120.000 y la membresía ganaba otros 30 días
        var membresia = BuildMembership(EstadoMembresia.ACTIVA, ColombiaClock.Now.AddDays(20));
        var finAntes = membresia.FechaFin;

        await ApproveAsync(Abono(2, 1_000m, EstadoPago.PENDIENTE), membresia);

        Assert.Equal(finAntes, membresia.FechaFin);
        Assert.Equal(1_000m, membresia.AbonadoPeriodoAbiertoCOP);
    }

    [Fact]
    public async Task ApproveAsync_AbonosQueCompletanLaCuota_LaCubrenUnaSolaVez()
    {
        var membresia = BuildMembership(EstadoMembresia.ACTIVA, ColombiaClock.Now.AddDays(5));
        var finAntes = membresia.FechaFin;

        await ApproveAsync(Abono(1, 60_000m, EstadoPago.PENDIENTE), membresia);
        Assert.Equal(finAntes, membresia.FechaFin);
        Assert.Equal(60_000m, membresia.AbonadoPeriodoAbiertoCOP);

        await ApproveAsync(Abono(2, 60_000m, EstadoPago.PENDIENTE), membresia);
        Assert.Equal(finAntes.AddDays(30), membresia.FechaFin);
        Assert.Equal(0m, membresia.AbonadoPeriodoAbiertoCOP);

        // El siguiente abono va a la cuota siguiente: 1.000 COP no alcanzan para cubrir otra
        await ApproveAsync(Abono(3, 1_000m, EstadoPago.PENDIENTE), membresia);
        Assert.Equal(finAntes.AddDays(30), membresia.FechaFin);
        Assert.Equal(1_000m, membresia.AbonadoPeriodoAbiertoCOP);
    }

    [Fact]
    public async Task ApproveAsync_AbonosQueSePasanDeLaCuota_RegistranElSaldoAFavor()
    {
        var membresia = BuildMembership(EstadoMembresia.ACTIVA, ColombiaClock.Today.AddDays(5), abonado: 70_000m);

        var aprobado = await ApproveAsync(Abono(8, 80_000m, EstadoPago.PENDIENTE), membresia);

        Assert.Equal(30_000m, aprobado.SaldoFavorGeneradoCOP);
        Assert.Equal(0m, membresia.AbonadoPeriodoAbiertoCOP);
        var movimiento = Assert.Single(_movimientos);
        Assert.Equal(TipoMovimientoSaldo.GENERADO, movimiento.Tipo);
        Assert.Equal(30_000m, movimiento.MontoCOP);
        Assert.Equal((UsuarioId, (int?)MembresiaId, (int?)8, (int?)2),
            (movimiento.UsuarioId, movimiento.MembresiaId, movimiento.PagoId, movimiento.RegistradoPorId));
        Assert.Contains("Pago #8: sobró de la cuota del", movimiento.Detalle);
    }

    [Fact]
    public async Task ApproveAsync_PagoDeUnaMembresiaCanceladaQueYaNoDebe_QuedaCompletoComoSaldoAFavor()
    {
        // Se envió antes de cancelar: al aprobarlo ya no hay cuota que cubrir
        var membresia = BuildMembership(EstadoMembresia.SUSPENDIDA, ColombiaClock.Today.AddDays(10));
        membresia.FechaCancelacion = ColombiaClock.Now;

        var aprobado = await ApproveAsync(Abono(9, 50_000m, EstadoPago.PENDIENTE), membresia);

        Assert.Equal(50_000m, aprobado.SaldoFavorGeneradoCOP);
        Assert.Equal("Pago #9: la membresía ya no tenía cuotas por pagar", Assert.Single(_movimientos).Detalle);
        Assert.Equal(EstadoMembresia.SUSPENDIDA, membresia.Estado);
    }

    [Fact]
    public async Task ManualRegisterAsync_MensualidadConAbonosPrevios_RegistraElSaldoAFavor()
    {
        var membresia = BuildMembership(EstadoMembresia.ACTIVA, ColombiaClock.Today.AddDays(5), abonado: 20_000m);
        _repositoryMock.Setup(r => r.GetMembresiaByIdAsync(MembresiaId)).ReturnsAsync(membresia);
        SetupMembershipPayments();

        var result = await _service.ManualRegisterAsync(aprobadorId: 2, new ManualPaymentDto
        {
            UsuarioId = UsuarioId,
            MembresiaId = MembresiaId,
            TipoPago = TipoPago.MENSUALIDAD_TOTAL,
            MontoCOP = 120_000m
        });

        Assert.Equal(20_000m, result.SaldoFavorGeneradoCOP);
        Assert.Equal(20_000m, Assert.Single(_movimientos).MontoCOP);
    }

    [Fact]
    public async Task ApproveAsync_AbonosSobreMembresiaConCuotasVencidas_CubrenLaMasAntiguaYSigueVencida()
    {
        // Terminaron tres periodos sin pagarse: aun con la fecha límite más larga (un mes), al menos dos están vencidos
        var hoy = ColombiaClock.Today;
        var membresia = BuildMembership(EstadoMembresia.VENCIDA, hoy.AddDays(-75), abonado: 70_000m);

        await ApproveAsync(Abono(5, 50_000m, EstadoPago.PENDIENTE), membresia);

        Assert.Equal(hoy.AddDays(-45), membresia.FechaFin.Date);
        Assert.Equal(0m, membresia.AbonadoPeriodoAbiertoCOP);
        Assert.Equal(EstadoMembresia.VENCIDA, membresia.Estado);
    }

    [Fact]
    public async Task CreateAsync_ElTopeDelAbonoDescuentaSoloLosAprobados()
    {
        // Caso de la prueba del 23 de noviembre: un abono de 120.000 COP se aceptó encima de uno ya aprobado. Los que
        // esperan revisión no descuentan: si se aprueban y sobra, queda como saldo a favor
        _repositoryMock.Setup(r => r.GetMembresiaByIdAsync(MembresiaId))
            .ReturnsAsync(BuildMembership(EstadoMembresia.ACTIVA, ColombiaClock.Now.AddDays(20), abonado: 60_000m));
        SetupMembershipPayments(
            Abono(1, 60_000m, EstadoPago.APROBADO, ColombiaClock.Now.AddMinutes(-30)),
            Abono(2, 30_000m, EstadoPago.PENDIENTE));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(UsuarioId,
            new CreatePaymentDto { MembresiaId = MembresiaId, TipoPago = TipoPago.ABONO_PARCIAL, MontoCOP = 120_000m }));
        Assert.Contains("60.000", ex.Message.Replace(',', '.'));
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(UsuarioId,
            new CreatePaymentDto { MembresiaId = MembresiaId, TipoPago = TipoPago.ABONO_PARCIAL, MontoCOP = 60_001m }));
        _repositoryMock.Verify(r => r.CreateAsync(It.IsAny<Pago>()), Times.Never);

        var created = await _service.CreateAsync(UsuarioId,
            new CreatePaymentDto { MembresiaId = MembresiaId, TipoPago = TipoPago.ABONO_PARCIAL, MontoCOP = 60_000m });
        Assert.Equal("PENDIENTE", created.Estado);
    }

    [Fact]
    public async Task CreateAsync_AbonoConCentavos_SeRechaza()
    {
        _repositoryMock.Setup(r => r.GetMembresiaByIdAsync(MembresiaId))
            .ReturnsAsync(BuildMembership(EstadoMembresia.ACTIVA, ColombiaClock.Now.AddDays(20)));
        SetupMembershipPayments();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(UsuarioId,
            new CreatePaymentDto { MembresiaId = MembresiaId, TipoPago = TipoPago.ABONO_PARCIAL, MontoCOP = 50_000.50m }));

        Assert.Equal("El monto debe ser un valor en pesos, sin centavos.", ex.Message);
        _repositoryMock.Verify(r => r.CreateAsync(It.IsAny<Pago>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_CuotaCubiertaConAbonos_PermiteAbonarALaSiguiente()
    {
        // Los dos abonos aprobados ya cubrieron una cuota: lo abonado a la cuota abierta volvió a cero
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
    public async Task CreateAsync_MembresiaCanceladaSinCuotas_RechazaElPago()
    {
        var membresia = BuildMembership(EstadoMembresia.SUSPENDIDA, ColombiaClock.Now.AddDays(10));
        membresia.FechaCancelacion = ColombiaClock.Now.AddDays(-2);
        _repositoryMock.Setup(r => r.GetMembresiaByIdAsync(MembresiaId)).ReturnsAsync(membresia);
        SetupMembershipPayments();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(UsuarioId,
            new CreatePaymentDto { MembresiaId = MembresiaId, TipoPago = TipoPago.MENSUALIDAD_TOTAL, MontoCOP = 120_000m }));

        Assert.Contains("cancelada", ex.Message);
        _repositoryMock.Verify(r => r.CreateAsync(It.IsAny<Pago>()), Times.Never);
    }

    [Fact]
    public async Task ManualRegisterAsync_MensualidadSobreMembresiaConUnaCuotaSinPagar_LaCubreYLaActiva()
    {
        // Antes la membresía se reiniciaba desde hoy; ahora se cubre el periodo que terminó y sigue el que está en curso
        var membresia = BuildMembership(EstadoMembresia.VENCIDA, ColombiaClock.Now.AddDays(-5));
        var inicioAntes = membresia.FechaInicio;
        var finAntes = membresia.FechaFin;
        _repositoryMock.Setup(r => r.GetMembresiaByIdAsync(MembresiaId)).ReturnsAsync(membresia);
        SetupMembershipPayments();

        var result = await _service.ManualRegisterAsync(aprobadorId: 2, new ManualPaymentDto
        {
            UsuarioId = UsuarioId,
            MembresiaId = MembresiaId,
            TipoPago = TipoPago.MENSUALIDAD_TOTAL,
            MontoCOP = 120_000m
        });

        Assert.Equal("APROBADO", result.Estado);
        Assert.Equal(EstadoMembresia.ACTIVA, membresia.Estado);
        Assert.Equal(inicioAntes, membresia.FechaInicio);
        Assert.Equal(finAntes.AddDays(30), membresia.FechaFin);
        _repositoryMock.Verify(r => r.UpdateMembresiaAsync(membresia), Times.Once);
    }

    [Fact]
    public async Task ManualRegisterAsync_PagarUnaDeTresCuotas_DejaDosPendientes()
    {
        var hoy = ColombiaClock.Today;
        var membresia = BuildMembership(EstadoMembresia.VENCIDA, hoy.AddDays(-75));
        _repositoryMock.Setup(r => r.GetMembresiaByIdAsync(MembresiaId)).ReturnsAsync(membresia);
        SetupMembershipPayments();
        var usuario = new Usuario { Id = UsuarioId, Nombre = "Mario", Apellido = "Miembro", Membresias = [membresia] };
        // Los tres periodos terminaron; según el día del mes, el último puede estar todavía por pagar
        var antes = PaymentService.BuildOverdueItem(usuario, [], ColombiaClock.Now);
        Assert.Equal(3, antes.MesesEnMora + antes.CuotasPorPagar);

        await _service.ManualRegisterAsync(aprobadorId: 2, new ManualPaymentDto
        {
            UsuarioId = UsuarioId,
            MembresiaId = MembresiaId,
            TipoPago = TipoPago.MENSUALIDAD_TOTAL,
            MontoCOP = 120_000m
        });

        var item = PaymentService.BuildOverdueItem(usuario, [], ColombiaClock.Now);
        Assert.Equal(2, item.MesesEnMora + item.CuotasPorPagar);
        Assert.Equal(240_000m, item.DeudaAcumuladaCOP + item.PorPagarCOP);
        Assert.Equal(EstadoMembresia.VENCIDA, membresia.Estado);
    }

    [Fact]
    public async Task ManualRegisterAsync_AbonoQueNoCompletaLaCuota_LoAcumulaSinMoverLaFecha()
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
        Assert.Equal(50_000m, membresia.AbonadoPeriodoAbiertoCOP);
        _repositoryMock.Verify(r => r.UpdateMembresiaAsync(membresia), Times.Once);
    }
}
