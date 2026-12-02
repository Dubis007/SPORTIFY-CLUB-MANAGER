using Moq;
using Sportify.Application.DTOs.Payments;
using Sportify.Application.Exceptions;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;

namespace Sportify.Tests.Services;

/// <summary>Pruebas unitarias de <see cref="PaymentService"/> con el repositorio simulado.</summary>
public class PaymentServiceTests
{
    private readonly Mock<IPaymentRepository> _repositoryMock = new();
    private readonly Mock<IFileStorageService> _fileStorageMock = new();
    private readonly PaymentService _service;

    public PaymentServiceTests()
    {
        _service = new PaymentService(_repositoryMock.Object, _fileStorageMock.Object);
    }

    [Fact]
    public async Task CreateAsync_CreaPagoPendiente_YLlamaAlRepositorio()
    {
        var dto = new CreatePaymentDto { MembresiaId = 5, MontoCOP = 80_000m };
        _repositoryMock.Setup(r => r.GetMembresiaByIdAsync(5)).ReturnsAsync(new Membresia
        {
            Id = 5,
            UsuarioId = 7,
            PlanMembresia = new PlanMembresia { Id = 1, Nombre = "Plan Basico", PrecioCOP = 80_000m, DuracionDias = 30 }
        });
        _repositoryMock
            .Setup(r => r.CreateAsync(It.IsAny<Pago>()))
            .ReturnsAsync((Pago p) => p);

        var result = await _service.CreateAsync(usuarioId: 7, dto);

        Assert.Equal("PENDIENTE", result.Estado);
        Assert.Equal(7, result.UsuarioId);
        Assert.Equal(80_000m, result.MontoCOP);
        _repositoryMock.Verify(r => r.CreateAsync(It.Is<Pago>(p =>
            p.UsuarioId == 7 &&
            p.MembresiaId == 5 &&
            p.MontoCOP == 80_000m &&
            p.Estado == EstadoPago.PENDIENTE)), Times.Once);
    }

    [Fact]
    public async Task ApproveAsync_PagoPendienteConMembresia_ApruebaYActivaMembresia()
    {
        var hoy = Sportify.Domain.Time.ColombiaClock.Today;
        var membresia = new Membresia
        {
            Id = 3,
            UsuarioId = 7,
            Estado = EstadoMembresia.PENDIENTE,
            FechaInicio = hoy.AddDays(-20),
            FechaFin = hoy.AddDays(10),
            PlanMembresia = new PlanMembresia { Id = 1, Nombre = "Plan Basico", PrecioCOP = 80_000m, DuracionDias = 30 }
        };
        var pago = new Pago
        {
            Id = 10,
            UsuarioId = 7,
            MembresiaId = membresia.Id,
            Membresia = membresia,
            MontoCOP = 80_000m,
            Estado = EstadoPago.PENDIENTE,
            Comprobante = new ComprobantePago
            {
                PagoId = 10,
                RutaArchivo = "receipts/soporte-10.pdf",
                NombreArchivo = "soporte-10.pdf",
                TipoMime = "application/pdf",
                TamanoBytes = 1024
            }
        };
        _repositoryMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(pago);

        var result = await _service.ApproveAsync(pagoId: 10, aprobadorId: 1);

        Assert.Equal("APROBADO", result.Estado);
        Assert.NotNull(result.FechaAprobacion);
        Assert.Equal(1, pago.AprobadoPorId);
        Assert.Equal(EstadoMembresia.ACTIVA, membresia.Estado);
        Assert.Equal(hoy.AddDays(40), membresia.FechaFin);
        _repositoryMock.Verify(r => r.UpdateAsync(pago), Times.Once);
    }

    [Fact]
    public async Task ApproveAsync_PagoNoManualSinComprobante_SeRechazaSinAprobar()
    {
        var hoy = Sportify.Domain.Time.ColombiaClock.Today;
        var membresia = new Membresia
        {
            Id = 3,
            UsuarioId = 7,
            Estado = EstadoMembresia.PENDIENTE,
            FechaInicio = hoy.AddDays(-20),
            FechaFin = hoy.AddDays(10),
            PlanMembresia = new PlanMembresia { Id = 1, Nombre = "Plan Basico", PrecioCOP = 80_000m, DuracionDias = 30 }
        };
        var pago = new Pago
        {
            Id = 11,
            UsuarioId = 7,
            MembresiaId = membresia.Id,
            Membresia = membresia,
            MontoCOP = 80_000m,
            Estado = EstadoPago.PENDIENTE,
            Comprobante = null
        };
        _repositoryMock.Setup(r => r.GetByIdAsync(11)).ReturnsAsync(pago);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.ApproveAsync(pagoId: 11, aprobadorId: 1));

        Assert.Contains("sin comprobante", ex.Message);
        Assert.Equal(EstadoPago.PENDIENTE, pago.Estado);
        Assert.Equal(EstadoMembresia.PENDIENTE, membresia.Estado);
        _repositoryMock.Verify(r => r.UpdateAsync(It.IsAny<Pago>()), Times.Never);
    }

    [Fact]
    public async Task ManualRegisterAsync_SinComprobante_ApruebaSinExigirSoporte()
    {
        _repositoryMock.Setup(r => r.UserExistsAsync(4)).ReturnsAsync(true);
        _repositoryMock.Setup(r => r.CreateAsync(It.IsAny<Pago>())).ReturnsAsync((Pago p) => p);

        var result = await _service.ManualRegisterAsync(aprobadorId: 2, new ManualPaymentDto
        {
            UsuarioId = 4,
            TipoPago = TipoPago.OTRO,
            DescripcionConcepto = "Pago en efectivo en sede",
            MontoCOP = 25_000m
        });

        Assert.Equal("APROBADO", result.Estado);
        Assert.False(result.TieneComprobante);
    }

    [Fact]
    public async Task RejectAsync_ComentarioMenorA10Caracteres_LanzaInvalidOperation()
    {
        var dto = new RejectPaymentDto { ComentarioRechazo = "Corto" };

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.RejectAsync(pagoId: 10, aprobadorId: 1, dto));

        _repositoryMock.Verify(r => r.GetByIdAsync(It.IsAny<int>()), Times.Never);
        _repositoryMock.Verify(r => r.UpdateAsync(It.IsAny<Pago>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_MontoManipuladoDistintoAlPlan_LanzaInvalidOperationException()
    {
        var membresia = new Membresia
        {
            Id = 5,
            UsuarioId = 7,
            PlanMembresia = new PlanMembresia { Id = 2, Nombre = "Plan Premium", PrecioCOP = 120_000m }
        };
        _repositoryMock.Setup(r => r.GetMembresiaByIdAsync(5)).ReturnsAsync(membresia);

        var dto = new CreatePaymentDto { MembresiaId = 5, MontoCOP = 1_000m };

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.CreateAsync(usuarioId: 7, dto));

        _repositoryMock.Verify(r => r.CreateAsync(It.IsAny<Pago>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_MembresiaDeOtroUsuario_LanzaForbiddenAccessException()
    {
        var membresiaAjena = new Membresia
        {
            Id = 5,
            UsuarioId = 99,
            PlanMembresia = new PlanMembresia { Id = 2, Nombre = "Plan Premium", PrecioCOP = 120_000m }
        };
        _repositoryMock.Setup(r => r.GetMembresiaByIdAsync(5)).ReturnsAsync(membresiaAjena);

        var dto = new CreatePaymentDto { MembresiaId = 5, MontoCOP = 120_000m };

        // 403 y no 401: con 401 el frontend da la sesión por vencida y saca al usuario
        await Assert.ThrowsAsync<ForbiddenAccessException>(
            () => _service.CreateAsync(usuarioId: 7, dto));

        _repositoryMock.Verify(r => r.CreateAsync(It.IsAny<Pago>()), Times.Never);
    }

    [Fact]
    public async Task GlobalExceptionHandler_ForbiddenAccess_Responde403ConElMotivo()
    {
        var handler = new Sportify.Api.Middlewares.GlobalExceptionHandler(
            Microsoft.Extensions.Logging.Abstractions.NullLogger<Sportify.Api.Middlewares.GlobalExceptionHandler>.Instance);
        var context = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        var handled = await handler.TryHandleAsync(
            context,
            new ForbiddenAccessException("No se permite registrar pagos sobre una membresía de otro usuario."),
            CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(403, context.Response.StatusCode);
        context.Response.Body.Position = 0;
        var body = await new StreamReader(context.Response.Body).ReadToEndAsync();
        Assert.Contains("membresía de otro usuario", body);
    }

    [Fact]
    public async Task CreateAsync_MontoMenorOIgualACero_LanzaArgumentException()
    {
        var dto = new CreatePaymentDto { MembresiaId = 5, MontoCOP = 0m };

        await Assert.ThrowsAsync<ArgumentException>(
            () => _service.CreateAsync(usuarioId: 7, dto));

        _repositoryMock.Verify(r => r.CreateAsync(It.IsAny<Pago>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_PagoCompetencia_ExigeCompetenciaIdYValidaCostoInscripcion()
    {
        // CompetenciaId nulo debe fallar
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.CreateAsync(usuarioId: 7, new CreatePaymentDto
            {
                TipoPago = TipoPago.COMPETENCIA,
                CompetenciaId = null,
                MontoCOP = 45_000m
            }));

        _repositoryMock.Setup(r => r.GetCompetenciaByIdAsync(3)).ReturnsAsync(new Competencia
        {
            Id = 3,
            Nombre = "Torneo Departamental",
            CostoInscripcionCOP = 45_000m
        });

        // Monto distinto al costo de la competencia debe fallar
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            _service.CreateAsync(usuarioId: 7, new CreatePaymentDto
            {
                TipoPago = TipoPago.COMPETENCIA,
                CompetenciaId = 3,
                MontoCOP = 10_000m
            }));

        // Monto exacto y CompetenciaId válido se asocia y registra
        _repositoryMock.Setup(r => r.CreateAsync(It.IsAny<Pago>())).ReturnsAsync((Pago p) => p);
        var created = await _service.CreateAsync(usuarioId: 7, new CreatePaymentDto
        {
            TipoPago = TipoPago.COMPETENCIA,
            CompetenciaId = 3,
            MontoCOP = 45_000m
        });

        Assert.Equal("COMPETENCIA", created.TipoPago);
        Assert.Equal(3, created.CompetenciaId);
        Assert.Equal(45_000m, created.MontoCOP);
    }

    [Fact]
    public async Task CreateAsync_PagoOtro_ExigeDescripcionConceptoObligatorio()
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            _service.CreateAsync(usuarioId: 7, new CreatePaymentDto
            {
                TipoPago = TipoPago.OTRO,
                MontoCOP = 35_000m,
                DescripcionConcepto = "   "
            }));

        _repositoryMock.Setup(r => r.CreateAsync(It.IsAny<Pago>())).ReturnsAsync((Pago p) => p);
        var created = await _service.CreateAsync(usuarioId: 7, new CreatePaymentDto
        {
            TipoPago = TipoPago.OTRO,
            MontoCOP = 35_000m,
            DescripcionConcepto = "Uniforme oficial de competencia"
        });

        Assert.Equal("OTRO", created.TipoPago);
        Assert.Equal("Uniforme oficial de competencia", created.DescripcionConcepto);
    }

    [Theory]
    [InlineData(TipoPago.OTRO)]
    [InlineData(TipoPago.MENSUALIDAD_TOTAL)] // Sin membresía no hay cuota con la cual comparar el monto
    [InlineData(TipoPago.ABONO_PARCIAL)]
    public async Task CreateYManual_MontoConCentavos_SeRechazaSinCrearElPago(TipoPago tipo)
    {
        _repositoryMock.Setup(r => r.UserExistsAsync(4)).ReturnsAsync(true);

        var enviado = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.CreateAsync(usuarioId: 4,
            new CreatePaymentDto { TipoPago = tipo, DescripcionConcepto = "Uniforme", MontoCOP = 35_000.50m }));
        var manual = await Assert.ThrowsAsync<InvalidOperationException>(() => _service.ManualRegisterAsync(aprobadorId: 2,
            new ManualPaymentDto { UsuarioId = 4, TipoPago = tipo, DescripcionConcepto = "Uniforme", MontoCOP = 35_000.50m }));

        Assert.Equal("El monto debe ser un valor en pesos, sin centavos.", enviado.Message);
        Assert.Equal(enviado.Message, manual.Message);
        _repositoryMock.Verify(r => r.CreateAsync(It.IsAny<Pago>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_Competencia_SePagaPorSuCostoOficialAunqueTengaCentavos()
    {
        _repositoryMock.Setup(r => r.GetCompetenciaByIdAsync(3)).ReturnsAsync(new Competencia
        {
            Id = 3,
            Nombre = "Torneo Departamental",
            CostoInscripcionCOP = 45_000.50m
        });
        _repositoryMock.Setup(r => r.CreateAsync(It.IsAny<Pago>())).ReturnsAsync((Pago p) => p);

        var created = await _service.CreateAsync(usuarioId: 7,
            new CreatePaymentDto { TipoPago = TipoPago.COMPETENCIA, CompetenciaId = 3, MontoCOP = 45_000.50m });

        Assert.Equal(45_000.50m, created.MontoCOP);
    }

    private static readonly DateTime CorteNoviembre = new(2026, 11, 20);

    private static Membresia MembresiaMensual(int id, EstadoMembresia estado, DateTime fechaFin, decimal precio = 100_000m, int dias = 30) => new()
    {
        Id = id,
        UsuarioId = 4,
        Estado = estado,
        FechaInicio = fechaFin.AddDays(-dias),
        FechaFin = fechaFin,
        PlanMembresia = new PlanMembresia { Id = 2, Nombre = "Plan Club", PrecioCOP = precio, DuracionDias = dias }
    };

    private static Pago MensualidadAprobada(int id, DateTime fecha) => new()
    {
        Id = id, UsuarioId = 4, MembresiaId = 1, TipoPago = TipoPago.MENSUALIDAD_TOTAL, MontoCOP = 100_000m,
        Estado = EstadoPago.APROBADO, FechaPago = fecha, FechaAprobacion = fecha
    };

    private static readonly List<LiquidacionMensual> LiquidacionesOctubreNoviembre =
    [
        new() { UsuarioId = 4, Anio = 2026, Mes = 10, MontoLiquidadoCOP = 100_000m },
        new() { UsuarioId = 4, Anio = 2026, Mes = 11, MontoLiquidadoCOP = 50_000m } // Medio mes
    ];

    [Fact]
    public void BuildOverdueItem_CalculaMoraAcumuladaSinInteresesYRespetaAutorizacion()
    {
        // Al 20 de noviembre terminaron sin pagarse tres periodos: 14 de septiembre, 14 de octubre y 13 de noviembre, y
        // los tres pasaron su fecha límite. Cada uno vale la liquidación del mes que ocupa la mayor parte del periodo o
        // la mensualidad del plan, sin recargos; del más antiguo ya abonó 40.000
        var membresia = MembresiaMensual(1, EstadoMembresia.VENCIDA, new DateTime(2026, 9, 14));
        membresia.PlanMembresia.DuracionDias = 0; // Sin duración en el plan se toman 30 días
        membresia.AbonadoPeriodoAbiertoCOP = 40_000m;
        var user = new Usuario
        {
            Id = 4,
            Nombre = "Mario",
            Apellido = "Deudor",
            AutorizadoEntrenarEnMora = true,
            Membresias = [membresia],
            Pagos =
            [
                new()
                {
                    Id = 50, UsuarioId = 4, MembresiaId = 1, TipoPago = TipoPago.ABONO_PARCIAL, MontoCOP = 40_000m,
                    Estado = EstadoPago.APROBADO, FechaPago = new DateTime(2026, 10, 5)
                },
                new()
                {
                    Id = 51, UsuarioId = 4, MembresiaId = 1, TipoPago = TipoPago.ABONO_PARCIAL, MontoCOP = 10_000m,
                    Estado = EstadoPago.PENDIENTE, FechaPago = new DateTime(2026, 11, 18)
                }
            ]
        };

        var item = PaymentService.BuildOverdueItem(user, LiquidacionesOctubreNoviembre, CorteNoviembre);

        Assert.Equal(3, item.MesesEnMora);
        Assert.Equal(0, item.CuotasPorPagar);
        Assert.Equal(300_000m, item.TotalLiquidadoSinRecargosCOP);
        Assert.Equal(40_000m, item.TotalAbonadoAprobadoCOP);
        Assert.Equal(260_000m, item.DeudaAcumuladaCOP);
        Assert.Equal(1, item.MembresiaId);
        Assert.Equal(new DateTime(2026, 9, 15), item.FechaLimitePago);
        Assert.Equal(100_000m, item.ValorCuotaCOP);
        Assert.Equal(60_000m, item.SaldoCuotaCOP); // 100.000 - 40.000 aprobados: los 10.000 por revisar van aparte
        Assert.True(item.AutorizadoEntrenarEnMora);
        var detalle = Assert.Single(item.Membresias);
        Assert.Equal(3, detalle.CuotasVencidas);
        Assert.Equal(10_000m, detalle.AbonosPendientesCOP);
        Assert.False(detalle.MoraCongelada);
    }

    [Fact]
    public void BuildOverdueItem_IncluyeElSaldoAFavor()
    {
        var user = new Usuario { Id = 4, Membresias = [MembresiaMensual(1, EstadoMembresia.ACTIVA, new DateTime(2026, 11, 30))] };

        var conSaldo = PaymentService.BuildOverdueItem(user, [], CorteNoviembre, new Dictionary<int, decimal> { [4] = 30_000m });
        var yaAplicado = PaymentService.BuildOverdueItem(user, [], CorteNoviembre, new Dictionary<int, decimal> { [4] = 0m });
        var nunca = PaymentService.BuildOverdueItem(user, [], CorteNoviembre, new Dictionary<int, decimal> { [5] = 10_000m });

        Assert.Equal((30_000m, true), (conSaldo.SaldoFavorCOP, conSaldo.TieneMovimientosSaldoFavor));
        Assert.Equal((0m, true), (yaAplicado.SaldoFavorCOP, yaAplicado.TieneMovimientosSaldoFavor));
        Assert.Equal((0m, false), (nunca.SaldoFavorCOP, nunca.TieneMovimientosSaldoFavor));
    }

    [Fact]
    public void BuildOverdueItem_PagosDeMesesAnteriores_NoEscondenLaCuotaVencida()
    {
        // Antes se descontaban todos los pagos aprobados desde siempre: doce mensualidades viejas dejaban la deuda en 0
        var pagos = Enumerable.Range(0, 12).Select(i => MensualidadAprobada(100 + i, new DateTime(2025, 11, 5).AddMonths(i))).ToList();
        var user = new Usuario { Id = 4, Membresias = [MembresiaMensual(1, EstadoMembresia.ACTIVA, new DateTime(2026, 10, 31))], Pagos = pagos };

        var item = PaymentService.BuildOverdueItem(user, LiquidacionesOctubreNoviembre, CorteNoviembre);

        Assert.Equal(1, item.MesesEnMora);
        Assert.Equal(100_000m, item.DeudaAcumuladaCOP);
    }

    [Fact]
    public void BuildOverdueItem_LiquidacionYaPagada_NoCuentaComoCuotaVencida()
    {
        // Antes cada liquidación registrada contaba como un mes en mora, aunque ya estuviera pagada
        var membresia = MembresiaMensual(1, EstadoMembresia.ACTIVA, new DateTime(2026, 11, 30));
        membresia.FechaInicio = new DateTime(2026, 10, 1);
        var user = new Usuario { Id = 4, Membresias = [membresia], Pagos = [MensualidadAprobada(1, new DateTime(2026, 11, 5))] };

        var enNoviembre = PaymentService.BuildOverdueItem(user, LiquidacionesOctubreNoviembre, CorteNoviembre);
        Assert.Equal(0, enNoviembre.MesesEnMora);
        Assert.Equal(0m, enNoviembre.DeudaAcumuladaCOP);

        // Noviembre, que se paga en diciembre, vale su liquidación
        var enDiciembre = PaymentService.BuildOverdueItem(user, LiquidacionesOctubreNoviembre, new DateTime(2026, 12, 10));
        Assert.Equal(1, enDiciembre.CuotasPorPagar);
        Assert.Equal(50_000m, enDiciembre.PorPagarCOP);
        Assert.Equal(new DateTime(2026, 12, 15), enDiciembre.FechaLimitePago);
        Assert.Equal(0, enDiciembre.MesesEnMora);
    }

    [Fact]
    public void BuildOverdueItem_PlanDe90Dias_CuentaPeriodosDelPlanYNoMesesDe30Dias()
    {
        var user = new Usuario
        {
            Id = 4,
            Membresias = [MembresiaMensual(1, EstadoMembresia.ACTIVA, CorteNoviembre.AddDays(-100), precio: 300_000m, dias: 90)]
        };

        var item = PaymentService.BuildOverdueItem(user, [], CorteNoviembre);

        Assert.Equal(2, item.MesesEnMora);
        Assert.Equal(600_000m, item.DeudaAcumuladaCOP);
    }

    [Fact]
    public void BuildOverdueItem_CanceladaYMembresiaNueva_SumaLaDeudaCongeladaYApuntaALaMasAntigua()
    {
        // Canceló el 20 de octubre debiendo la cuota de septiembre; volvió el 1 de noviembre con otra
        var cancelada = MembresiaMensual(1, EstadoMembresia.SUSPENDIDA, new DateTime(2026, 9, 30));
        cancelada.FechaCancelacion = new DateTime(2026, 10, 20);
        var nueva = MembresiaMensual(2, EstadoMembresia.ACTIVA, new DateTime(2026, 12, 1));
        nueva.FechaInicio = new DateTime(2026, 11, 1);
        var user = new Usuario { Id = 4, Membresias = [nueva, cancelada] };

        var item = PaymentService.BuildOverdueItem(user, [], CorteNoviembre);

        Assert.Equal(1, item.MesesEnMora);
        Assert.Equal(100_000m, item.DeudaAcumuladaCOP);
        Assert.Equal(1, item.MembresiaId);
        Assert.Equal("SUSPENDIDA", item.EstadoMembresia);
        Assert.Collection(item.Membresias,
            d => { Assert.Equal(1, d.MembresiaId); Assert.True(d.MoraCongelada); Assert.True(d.AdmitePagos); Assert.Equal(new DateTime(2026, 10, 20), d.FechaCorteMora); },
            d => { Assert.Equal(2, d.MembresiaId); Assert.False(d.MoraCongelada); Assert.Equal(0, d.CuotasVencidas); });
    }

    [Fact]
    public async Task ManualRegisterAsync_PagoCompetencia_NoAdjuntaEntidadCompetenciaYDevuelveNombre()
    {
        _repositoryMock.Setup(r => r.UserExistsAsync(5)).ReturnsAsync(true);
        _repositoryMock.Setup(r => r.GetCompetenciaByIdAsync(1)).ReturnsAsync(new Competencia
        {
            Id = 1,
            Nombre = "Torneo Relámpago",
            CostoInscripcionCOP = 50_000m
        });

        Pago? capturedPago = null;
        _repositoryMock.Setup(r => r.CreateAsync(It.IsAny<Pago>()))
            .Callback<Pago>(p => capturedPago = p)
            .ReturnsAsync((Pago p) => p);

        var result = await _service.ManualRegisterAsync(aprobadorId: 1, new ManualPaymentDto
        {
            UsuarioId = 5,
            CompetenciaId = 1,
            TipoPago = TipoPago.COMPETENCIA,
            MontoCOP = 50_000m
        });

        Assert.NotNull(capturedPago);
        Assert.Equal(1, capturedPago!.CompetenciaId);
        // Debe enviarse solo la FK para evitar que EF intente reinsertar Competencia desde AsNoTracking
        Assert.Null(capturedPago.Competencia);
        Assert.Equal(1, result.CompetenciaId);
        Assert.Equal("Torneo Relámpago", result.CompetenciaNombre);
        Assert.Equal("APROBADO", result.Estado);
    }

    [Fact]
    public async Task CreateYManual_ReferenciasInexistentes_Responden404SinCrearElPago()
    {
        // Caso de la prueba: membresía 999999 (deportista y contador) y usuario 999999 respondían 500
        _repositoryMock.Setup(r => r.UserExistsAsync(4)).ReturnsAsync(true);

        await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.CreateAsync(usuarioId: 4,
            new CreatePaymentDto { MembresiaId = 999_999, TipoPago = TipoPago.MENSUALIDAD_TOTAL, MontoCOP = 120_000m }));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.ManualRegisterAsync(aprobadorId: 2,
            new ManualPaymentDto { UsuarioId = 4, MembresiaId = 999_999, TipoPago = TipoPago.MENSUALIDAD_TOTAL, MontoCOP = 120_000m }));
        var ex = await Assert.ThrowsAsync<KeyNotFoundException>(() => _service.ManualRegisterAsync(aprobadorId: 2,
            new ManualPaymentDto { UsuarioId = 999_999, TipoPago = TipoPago.OTRO, DescripcionConcepto = "Uniforme", MontoCOP = 35_000m }));

        Assert.Contains("999999", ex.Message);
        _repositoryMock.Verify(r => r.CreateAsync(It.IsAny<Pago>()), Times.Never);
    }

    [Theory]
    [InlineData(TipoPago.MENSUALIDAD_TOTAL, 0)]
    [InlineData(TipoPago.ABONO_PARCIAL, 500)]
    [InlineData(TipoPago.OTRO, 999)]
    public async Task CreateYManual_MontoMenorAMilCOP_SeRechazaEnServicio(TipoPago tipo, decimal monto)
    {
        _repositoryMock.Setup(r => r.UserExistsAsync(4)).ReturnsAsync(true);

        var exMiembro = await Assert.ThrowsAsync<ArgumentException>(() => _service.CreateAsync(usuarioId: 4,
            new CreatePaymentDto { TipoPago = tipo, DescripcionConcepto = "Concepto", MontoCOP = monto }));
        var exManual = await Assert.ThrowsAsync<ArgumentException>(() => _service.ManualRegisterAsync(aprobadorId: 2,
            new ManualPaymentDto { UsuarioId = 4, TipoPago = tipo, DescripcionConcepto = "Concepto", MontoCOP = monto }));

        Assert.Contains("$1.000", exMiembro.Message);
        Assert.Contains("$1.000", exManual.Message);
        _repositoryMock.Verify(r => r.CreateAsync(It.IsAny<Pago>()), Times.Never);
    }
}
