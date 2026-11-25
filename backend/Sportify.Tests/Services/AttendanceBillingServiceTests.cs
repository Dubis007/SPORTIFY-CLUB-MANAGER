using Moq;
using Sportify.Application.DTOs.Payments;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;

namespace Sportify.Tests.Services;

public class AttendanceBillingServiceTests
{
    [Theory]
    [InlineData(16, "COMPLETO", 120_000)]
    [InlineData(20, "COMPLETO", 120_000)]
    [InlineData(15, "MITAD", 60_000)]
    [InlineData(8, "MITAD", 60_000)]
    [InlineData(0, "MITAD", 60_000)]
    public void CalculateSuggestedBilling_Applies16ThresholdForFullMonthAnd15ForHalfMonth(
        int asistenciasEfectivas,
        string expectedTipo,
        decimal expectedMonto)
    {
        var (tipo, monto, _) = AttendanceBillingService.CalculateSuggestedBilling(120_000m, asistenciasEfectivas);

        Assert.Equal(expectedTipo, tipo);
        Assert.Equal(expectedMonto, monto);
    }

    [Fact]
    public async Task GetMonthlyAuditAsync_CountsOnlyPresenteAndTarde_ExcludingAusenteAndExcusa()
    {
        var member = new Usuario
        {
            Id = 4,
            Nombre = "Camilo",
            Apellido = "Patinador",
            Activo = true,
            Membresias = new List<Membresia>
            {
                new()
                {
                    Id = 1,
                    UsuarioId = 4,
                    PlanMembresia = new PlanMembresia { Id = 2, Nombre = "Plan Premium", PrecioCOP = 120_000m }
                }
            }
        };

        var asistencias = new List<Asistencia>();
        // 14 PRESENTE + 2 TARDE = 16 efectivas -> COMPLETO (100%)
        for (var i = 1; i <= 14; i++)
            asistencias.Add(new Asistencia { UsuarioId = 4, Estado = EstadoAsistencia.PRESENTE });
        for (var i = 1; i <= 2; i++)
            asistencias.Add(new Asistencia { UsuarioId = 4, Estado = EstadoAsistencia.TARDE });
        // 3 AUSENTE + 2 EXCUSA (no cuentan)
        for (var i = 1; i <= 3; i++)
            asistencias.Add(new Asistencia { UsuarioId = 4, Estado = EstadoAsistencia.AUSENTE });
        for (var i = 1; i <= 2; i++)
            asistencias.Add(new Asistencia { UsuarioId = 4, Estado = EstadoAsistencia.EXCUSA });

        var repoMock = new Mock<IAttendanceBillingRepository>();
        repoMock.Setup(r => r.GetActiveMembersWithMembershipsAsync()).ReturnsAsync(new List<Usuario> { member });
        repoMock.Setup(r => r.GetAttendancesByMonthAsync(2026, 11)).ReturnsAsync(asistencias);
        repoMock.Setup(r => r.GetLiquidacionesByMonthAsync(2026, 11)).ReturnsAsync(new List<LiquidacionMensual>());

        var service = new AttendanceBillingService(repoMock.Object);
        var auditList = (await service.GetMonthlyAuditAsync(2026, 11)).ToList();

        var item = Assert.Single(auditList);
        Assert.Equal(16, item.AsistenciasEfectivas);
        Assert.Equal(14, item.TotalPresente);
        Assert.Equal(2, item.TotalTarde);
        Assert.Equal(3, item.TotalAusente);
        Assert.Equal(2, item.TotalExcusa);
        Assert.Equal("COMPLETO", item.TipoLiquidacionSugerida);
        Assert.Equal(120_000m, item.MontoSugeridoCOP);
    }

    [Fact]
    public async Task SettleMonthlyBillingAsync_CasoEspecial_CalculatesPriceDividedBy30TimesDays_AndRequiresObservation()
    {
        var member = new Usuario
        {
            Id = 4,
            Nombre = "Camilo",
            Apellido = "Patinador",
            Activo = true,
            Membresias = new List<Membresia>
            {
                new()
                {
                    Id = 1,
                    UsuarioId = 4,
                    PlanMembresia = new PlanMembresia { Id = 2, Nombre = "Plan Premium", PrecioCOP = 120_000m }
                }
            }
        };

        // 7 asistencias efectivas -> (120.000 / 30) * 7 = 4.000 * 7 = 28.000 COP
        var asistencias = Enumerable.Range(1, 7)
            .Select(_ => new Asistencia { UsuarioId = 4, Estado = EstadoAsistencia.PRESENTE })
            .ToList();

        var repoMock = new Mock<IAttendanceBillingRepository>();
        repoMock.Setup(r => r.GetActiveMembersWithMembershipsAsync()).ReturnsAsync(new List<Usuario> { member });
        repoMock.Setup(r => r.GetAttendancesByMonthAsync(2026, 11)).ReturnsAsync(asistencias);
        repoMock.Setup(r => r.UpsertLiquidacionAsync(It.IsAny<LiquidacionMensual>()))
            .ReturnsAsync((LiquidacionMensual l) => l);

        var service = new AttendanceBillingService(repoMock.Object);

        // Sin observación debe fallar
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.SettleMonthlyBillingAsync(2, new SettleMonthlyAttendanceDto
            {
                UsuarioId = 4,
                Anio = 2026,
                Mes = 11,
                TipoLiquidacion = "CASO_ESPECIAL",
                Observacion = ""
            }));

        // Con observación calcula (120.000 / 30) * 7 = 28.000 COP
        var settled = await service.SettleMonthlyBillingAsync(2, new SettleMonthlyAttendanceDto
        {
            UsuarioId = 4,
            Anio = 2026,
            Mes = 11,
            TipoLiquidacion = "CASO_ESPECIAL",
            Observacion = "Ingreso tardío autorizado por incapacidad médica"
        });

        Assert.Equal("CASO_ESPECIAL", settled.TipoLiquidacionAplicada);
        Assert.Equal(28_000m, settled.MontoFinalCobrarCOP);
        Assert.Equal("LIQUIDADA", settled.EstadoLiquidacionActual);
    }

    [Fact]
    public async Task SettleMonthlyBillingAsync_AccidenteYRegresoConOtraMembresia_LiquidaLaQueTeniaEseMes()
    {
        // La cancelada por el accidente tiene el periodo sin pagar más adelante que la nueva: antes el mes del accidente
        // quedaba en la membresía de mayor FechaFin, cualquiera que fuera
        var cancelada = new Membresia
        {
            Id = 1,
            UsuarioId = 4,
            Estado = EstadoMembresia.SUSPENDIDA,
            FechaCancelacion = new DateTime(2026, 10, 14),
            FechaInicio = new DateTime(2026, 9, 1),
            FechaFin = new DateTime(2026, 10, 31),
            PlanMembresia = new PlanMembresia { Id = 2, Nombre = "Plan Premium", PrecioCOP = 120_000m }
        };
        var nueva = new Membresia
        {
            Id = 2,
            UsuarioId = 4,
            Estado = EstadoMembresia.ACTIVA,
            FechaInicio = new DateTime(2026, 11, 5),
            FechaFin = new DateTime(2026, 12, 5),
            PlanMembresia = new PlanMembresia { Id = 1, Nombre = "Plan Básico", PrecioCOP = 50_000m }
        };
        var member = new Usuario { Id = 4, Nombre = "Camilo", Apellido = "Patinador", Activo = true, Membresias = [cancelada, nueva] };
        var asistencias = Enumerable.Range(1, 10).Select(_ => new Asistencia { UsuarioId = 4, Estado = EstadoAsistencia.PRESENTE }).ToList();

        var repoMock = new Mock<IAttendanceBillingRepository>();
        repoMock.Setup(r => r.GetActiveMembersWithMembershipsAsync()).ReturnsAsync([member]);
        repoMock.Setup(r => r.GetAttendancesByMonthAsync(2026, It.IsAny<int>())).ReturnsAsync(asistencias);
        repoMock.Setup(r => r.UpsertLiquidacionAsync(It.IsAny<LiquidacionMensual>())).ReturnsAsync((LiquidacionMensual l) => l);
        var service = new AttendanceBillingService(repoMock.Object);

        var octubre = await service.SettleMonthlyBillingAsync(2, new SettleMonthlyAttendanceDto
        {
            UsuarioId = 4, Anio = 2026, Mes = 10, TipoLiquidacion = "CASO_ESPECIAL", Observacion = "Accidente el 14 de octubre"
        });
        var noviembre = await service.SettleMonthlyBillingAsync(2, new SettleMonthlyAttendanceDto
        {
            UsuarioId = 4, Anio = 2026, Mes = 11, TipoLiquidacion = "AUTOMATICO"
        });

        Assert.Equal(1, octubre.MembresiaId);
        Assert.Equal(40_000m, octubre.MontoFinalCobrarCOP); // (120.000 / 30) × 10
        Assert.Equal(2, noviembre.MembresiaId);
        Assert.Equal(25_000m, noviembre.MontoFinalCobrarCOP);
    }
}
