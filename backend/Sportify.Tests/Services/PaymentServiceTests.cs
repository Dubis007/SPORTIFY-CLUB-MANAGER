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
        var membresia = new Membresia { Id = 3, Estado = EstadoMembresia.PENDIENTE };
        var pago = new Pago
        {
            Id = 10,
            UsuarioId = 7,
            MembresiaId = membresia.Id,
            Membresia = membresia,
            MontoCOP = 80_000m,
            Estado = EstadoPago.PENDIENTE
        };
        _repositoryMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(pago);

        var result = await _service.ApproveAsync(pagoId: 10, aprobadorId: 1);

        Assert.Equal("APROBADO", result.Estado);
        Assert.NotNull(result.FechaAprobacion);
        Assert.Equal(1, pago.AprobadoPorId);
        Assert.Equal(EstadoMembresia.ACTIVA, membresia.Estado);
        _repositoryMock.Verify(r => r.UpdateAsync(pago), Times.Once);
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

    [Fact]
    public void BuildOverdueItem_CalculaMoraAcumuladaSinInteresesYRespetaAutorizacion()
    {
        var user = new Usuario
        {
            Id = 4,
            Nombre = "Mario",
            Apellido = "Deudor",
            AutorizadoEntrenarEnMora = true,
            Membresias = new List<Membresia>
            {
                new()
                {
                    Id = 1,
                    UsuarioId = 4,
                    Estado = EstadoMembresia.VENCIDA,
                    FechaFin = new DateTime(2026, 9, 15),
                    PlanMembresia = new PlanMembresia { Id = 2, Nombre = "Plan Club", PrecioCOP = 100_000m }
                }
            },
            Pagos = new List<Pago>
            {
                new()
                {
                    Id = 50,
                    UsuarioId = 4,
                    MembresiaId = 1,
                    TipoPago = TipoPago.ABONO_PARCIAL,
                    MontoCOP = 40_000m,
                    Estado = EstadoPago.APROBADO,
                    FechaPago = new DateTime(2026, 10, 5)
                }
            }
        };

        var liquidaciones = new List<LiquidacionMensual>
        {
            new() { UsuarioId = 4, Anio = 2026, Mes = 10, MontoLiquidadoCOP = 100_000m },
            new() { UsuarioId = 4, Anio = 2026, Mes = 11, MontoLiquidadoCOP = 50_000m } // Medio mes
        };

        var item = PaymentService.BuildOverdueItem(user, liquidaciones, new DateTime(2026, 11, 20));

        Assert.Equal(150_000m, item.TotalLiquidadoSinRecargosCOP);
        Assert.Equal(40_000m, item.TotalAbonadoAprobadoCOP);
        Assert.Equal(110_000m, item.DeudaAcumuladaCOP);
        Assert.True(item.AutorizadoEntrenarEnMora);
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
}
