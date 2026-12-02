using Microsoft.EntityFrameworkCore;
using Moq;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Domain.Rules;
using Sportify.Domain.Time;
using Sportify.Infrastructure.Persistence;
using Sportify.Infrastructure.Repositories;

namespace Sportify.Tests.Services;

public class DashboardServiceTests
{
    [Fact]
    public async Task GetStatsAsync_ZeroMembers_GuardsDivisionByZeroAndFills12Months()
    {
        var mockRepo = new Mock<IDashboardRepository>();
        mockRepo.Setup(r => r.CountActiveUsersAsync()).ReturnsAsync(1);
        mockRepo.Setup(r => r.CountActiveSportMembersAsync()).ReturnsAsync(0);
        mockRepo.Setup(r => r.GetActiveMembersMembershipsAsync()).ReturnsAsync([]);
        mockRepo.Setup(r => r.GetActiveMembersSettlementsAsync()).ReturnsAsync([]);
        mockRepo.Setup(r => r.CountPaymentsByStatusAsync(EstadoPago.PENDIENTE, It.IsAny<DateTime?>(), It.IsAny<DateTime?>())).ReturnsAsync(0);
        mockRepo.Setup(r => r.SumApprovedPaymentsSinceAsync(It.IsAny<DateTime>(), It.IsAny<DateTime?>())).ReturnsAsync(0m);
        mockRepo.Setup(r => r.GetMonthlyApprovedPaymentsSinceAsync(It.IsAny<DateTime>(), It.IsAny<DateTime?>()))
            .ReturnsAsync(Array.Empty<(int Year, int Month, decimal TotalCOP)>());
        mockRepo.Setup(r => r.GetMonthlyNewUsersSinceAsync(It.IsAny<DateTime>()))
            .ReturnsAsync(Array.Empty<(int Year, int Month, int Count)>());
        mockRepo.Setup(r => r.GetMembershipsGroupedByStatusAsync())
            .ReturnsAsync(Array.Empty<(EstadoMembresia Estado, int Count)>());
        mockRepo.Setup(r => r.CountActiveMembersWithoutAttendanceSinceAsync(It.IsAny<DateTime>())).ReturnsAsync(0);

        var service = new DashboardService(mockRepo.Object);
        var stats = await service.GetStatsAsync();

        Assert.Equal(0, stats.TotalMiembrosDeportivos);
        Assert.Equal(0m, stats.TasaMembresiasAlDiaPct);
        Assert.Equal(12, stats.IngresosUltimos12Meses.Count);
        Assert.Equal(6, stats.IngresosPorMes.Count);
        Assert.Equal(0m, stats.IngresosAnualesCOP);
        Assert.Equal(0, stats.AlertasAccionables.TotalAlertas);
    }

    [Fact]
    public async Task GetStatsAsync_WithMembersAndAlerts_ComputesPercentageAnnualSumAndActionableAlerts()
    {
        var now = ColombiaClock.Now;
        var prevMonth = now.AddMonths(-1);

        var mockRepo = new Mock<IDashboardRepository>();
        mockRepo.Setup(r => r.CountActiveUsersAsync()).ReturnsAsync(12);
        mockRepo.Setup(r => r.CountActiveSportMembersAsync()).ReturnsAsync(8);
        // 6 al día y 2 en mora, que siguen ACTIVA porque nadie las marcó VENCIDA. La de 8 terminó hoy: sigue en curso
        Membresia Membresia(int usuario, DateTime fin, EstadoMembresia estado = EstadoMembresia.ACTIVA) => new()
        {
            Id = usuario,
            UsuarioId = usuario,
            Estado = estado,
            FechaInicio = fin.AddDays(-30),
            FechaFin = fin,
            PlanMembresia = new PlanMembresia { PrecioCOP = 50_000m, DuracionDias = 30 }
        };
        mockRepo.Setup(r => r.GetActiveMembersMembershipsAsync()).ReturnsAsync(
        [
            .. Enumerable.Range(1, 5).Select(id => Membresia(id, now.Date.AddDays(10))),
            Membresia(8, now.Date),
            Membresia(6, now.Date.AddDays(-60)),
            Membresia(7, now.Date.AddDays(-60)),
            // Cancelada y sin deuda: ni al día ni en mora
            Membresia(9, now.Date.AddDays(10), EstadoMembresia.SUSPENDIDA)
        ]);
        mockRepo.Setup(r => r.GetActiveMembersSettlementsAsync()).ReturnsAsync([]);
        mockRepo.Setup(r => r.CountPaymentsByStatusAsync(EstadoPago.PENDIENTE, It.IsAny<DateTime?>(), It.IsAny<DateTime?>())).ReturnsAsync(2);
        mockRepo.Setup(r => r.SumApprovedPaymentsSinceAsync(It.IsAny<DateTime>(), It.IsAny<DateTime?>())).ReturnsAsync(360000m);
        mockRepo.Setup(r => r.GetMonthlyApprovedPaymentsSinceAsync(It.IsAny<DateTime>(), It.IsAny<DateTime?>()))
            .ReturnsAsync(new List<(int Year, int Month, decimal TotalCOP)>
            {
                (prevMonth.Year, prevMonth.Month, 240000m),
                (now.Year, now.Month, 360000m)
            });
        mockRepo.Setup(r => r.GetMonthlyNewUsersSinceAsync(It.IsAny<DateTime>()))
            .ReturnsAsync(new List<(int Year, int Month, int Count)> { (now.Year, now.Month, 3) });
        mockRepo.Setup(r => r.GetMembershipsGroupedByStatusAsync())
            .ReturnsAsync(new List<(EstadoMembresia Estado, int Count)>
            {
                (EstadoMembresia.ACTIVA, 8),
                (EstadoMembresia.SUSPENDIDA, 1)
            });
        mockRepo.Setup(r => r.CountActiveMembersWithoutAttendanceSinceAsync(It.IsAny<DateTime>())).ReturnsAsync(3);

        var service = new DashboardService(mockRepo.Object);
        var stats = await service.GetStatsAsync();

        Assert.Equal(6, stats.MiembrosAlDia);
        Assert.Equal(8, stats.MembresiasActivas);
        Assert.Equal(75.0m, stats.TasaMembresiasAlDiaPct);
        Assert.Equal(600000m, stats.IngresosAnualesCOP);
        Assert.Equal(12, stats.IngresosUltimos12Meses.Count);
        Assert.Equal(3, stats.AlertasAccionables.MiembrosSinAsistencia21Dias);
        Assert.Equal(0, stats.AlertasAccionables.MembresiasPorVencer7Dias);
        Assert.Equal(2, stats.AlertasAccionables.DeportistasEnMora);
        Assert.Equal(2, stats.AlertasAccionables.PagosPendientesRevision);
        Assert.Equal(7, stats.AlertasAccionables.TotalAlertas);
    }

    [Fact]
    public void Inasistencia_SeMidePorLaFechaDelEntrenamientoYNoPorLaDelRegistro()
    {
        using var context = new SportifyDbContext(
            new DbContextOptionsBuilder<SportifyDbContext>().UseMySQL("Server=localhost;Database=sin_conexion").Options);

        var sql = DashboardRepository.ActiveMembersWithoutAttendanceSince(context, new DateTime(2026, 11, 4)).ToQueryString();

        Assert.Contains("FechaHora", sql);
        Assert.Contains("EliminadoEn", sql);
        Assert.DoesNotContain("FechaRegistro", sql);
    }

    [Fact]
    public async Task GetStatsAsync_AvisaDeLaCuotaQueSeDebePagarEnLosProximos7Dias()
    {
        var hoy = ColombiaClock.Today;
        var limite = MembershipDebtRules.UpcomingPaymentDeadline(hoy);
        var mockRepo = new Mock<IDashboardRepository>();
        mockRepo.Setup(r => r.GetMonthlyApprovedPaymentsSinceAsync(It.IsAny<DateTime>(), It.IsAny<DateTime?>())).ReturnsAsync([]);
        mockRepo.Setup(r => r.GetMonthlyNewUsersSinceAsync(It.IsAny<DateTime>())).ReturnsAsync([]);
        mockRepo.Setup(r => r.GetMembershipsGroupedByStatusAsync()).ReturnsAsync([]);
        mockRepo.Setup(r => r.GetActiveMembersSettlementsAsync()).ReturnsAsync([]);
        // Terminó ayer: se paga hasta el 15 que sigue
        mockRepo.Setup(r => r.GetActiveMembersMembershipsAsync()).ReturnsAsync(
        [
            new Membresia
            {
                Id = 1,
                UsuarioId = 1,
                Estado = EstadoMembresia.ACTIVA,
                FechaInicio = hoy.AddDays(-31),
                FechaFin = hoy.AddDays(-1),
                PlanMembresia = new PlanMembresia { PrecioCOP = 50_000m, DuracionDias = 30 }
            }
        ]);

        var stats = await new DashboardService(mockRepo.Object).GetStatsAsync();

        Assert.Equal((limite - hoy).Days <= 7 ? 1 : 0, stats.AlertasAccionables.MembresiasPorVencer7Dias);
        Assert.Equal(0, stats.AlertasAccionables.DeportistasEnMora);
        Assert.Equal(1, stats.MiembrosAlDia);
    }

    [Fact]
    public async Task GetLiveMetricsAsync_CuentaLoProgramadoDesdeLaHoraDeColombia()
    {
        var mockRepo = new Mock<IDashboardRepository>();
        mockRepo.Setup(r => r.GetMembershipsGroupedByStatusAsync())
            .ReturnsAsync(Array.Empty<(EstadoMembresia Estado, int Count)>());
        DateTime? entrenamientos = null, competencias = null;
        mockRepo.Setup(r => r.CountScheduledTrainingsAsync(It.IsAny<DateTime>()))
            .Callback<DateTime>(desde => entrenamientos = desde).ReturnsAsync(0);
        mockRepo.Setup(r => r.CountActiveCompetitionsAsync(It.IsAny<DateTime>()))
            .Callback<DateTime>(desde => competencias = desde).ReturnsAsync(0);

        await new DashboardService(mockRepo.Object).GetLiveMetricsAsync();

        Assert.Equal(ColombiaClock.Now, entrenamientos!.Value, TimeSpan.FromMinutes(1));
        Assert.Equal(ColombiaClock.Now, competencias!.Value, TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task GetLiveMetricsAsync_ZeroAttendances_GuardsDivisionByZeroForMicroservice2()
    {
        var mockRepo = new Mock<IDashboardRepository>();
        mockRepo.Setup(r => r.GetMembershipsGroupedByStatusAsync())
            .ReturnsAsync(new List<(EstadoMembresia Estado, int Count)>
            {
                (EstadoMembresia.ACTIVA, 4),
                (EstadoMembresia.PENDIENTE, 1)
            });
        mockRepo.Setup(r => r.SumAllApprovedPaymentsAsync(It.IsAny<DateTime?>(), It.IsAny<DateTime?>())).ReturnsAsync(480000m);
        mockRepo.Setup(r => r.CountPaymentsByStatusAsync(EstadoPago.PENDIENTE, It.IsAny<DateTime?>(), It.IsAny<DateTime?>())).ReturnsAsync(1);
        mockRepo.Setup(r => r.CountScheduledTrainingsAsync(It.IsAny<DateTime>())).ReturnsAsync(5);
        mockRepo.Setup(r => r.CountActiveCompetitionsAsync(It.IsAny<DateTime>())).ReturnsAsync(2);
        mockRepo.Setup(r => r.GetAttendanceTotalsAsync(It.IsAny<DateTime?>(), It.IsAny<DateTime?>())).ReturnsAsync((0, 0));

        var service = new DashboardService(mockRepo.Object);
        var metrics = await service.GetLiveMetricsAsync();

        Assert.Equal(4, metrics.MiembrosActivos);
        Assert.Equal(0, metrics.MembresiasVencidas);
        Assert.Equal(1, metrics.MembresiasPendientes);
        Assert.Equal(480000m, metrics.IngresosTotalesAprobados);
        Assert.Equal(0m, metrics.TasaAsistenciaPromedio);
    }

    [Fact]
    public async Task GetStatsAsync_IngresosPorMes_CompletaLos12MesesEnHoraColombiaYAcopla6MY12M()
    {
        var clock = new Mock<IColombiaClock>();
        // 1 de marzo de 2026 en Colombia -> ventana 12M va de abril 2025 a marzo 2026
        clock.Setup(c => c.Now).Returns(new DateTime(2026, 3, 1, 22, 30, 0, DateTimeKind.Unspecified));

        DateTime? desdeSerie = null, hastaSerie = null;
        DateTime? desdeMes = null, hastaMes = null;
        var mockRepo = new Mock<IDashboardRepository>();
        mockRepo.Setup(r => r.GetActiveMembersMembershipsAsync()).ReturnsAsync([]);
        mockRepo.Setup(r => r.GetActiveMembersSettlementsAsync()).ReturnsAsync([]);
        mockRepo.Setup(r => r.GetMonthlyNewUsersSinceAsync(It.IsAny<DateTime>())).ReturnsAsync([]);
        mockRepo.Setup(r => r.GetMembershipsGroupedByStatusAsync()).ReturnsAsync([]);
        mockRepo.Setup(r => r.SumApprovedPaymentsSinceAsync(It.IsAny<DateTime>(), It.IsAny<DateTime?>()))
            .Callback<DateTime, DateTime?>((d, h) => { desdeMes = d; hastaMes = h; })
            .ReturnsAsync(250_000m);
        mockRepo.Setup(r => r.GetMonthlyApprovedPaymentsSinceAsync(It.IsAny<DateTime>(), It.IsAny<DateTime?>()))
            .Callback<DateTime, DateTime?>((d, h) => { desdeSerie = d; hastaSerie = h; })
            .ReturnsAsync(
            [
                (2025, 4, 100_000m),
                (2025, 12, 180_000m),
                (2026, 3, 250_000m)
            ]);

        var stats = await new DashboardService(mockRepo.Object, clock.Object).GetStatsAsync();

        Assert.Equal(new DateTime(2025, 4, 1), desdeSerie);
        Assert.Equal(new DateTime(2026, 4, 1), hastaSerie);
        Assert.Equal(new DateTime(2026, 3, 1), desdeMes);
        Assert.Equal(new DateTime(2026, 4, 1), hastaMes);
        Assert.Equal(12, stats.IngresosUltimos12Meses.Count);
        Assert.Equal(6, stats.IngresosPorMes.Count);
        Assert.Equal((2025, 4, 100_000m), (stats.IngresosUltimos12Meses[0].Anio, stats.IngresosUltimos12Meses[0].Mes, stats.IngresosUltimos12Meses[0].TotalCOP));
        Assert.Equal((2025, 5, 0m), (stats.IngresosUltimos12Meses[1].Anio, stats.IngresosUltimos12Meses[1].Mes, stats.IngresosUltimos12Meses[1].TotalCOP));
        Assert.Equal((2025, 10, 0m), (stats.IngresosPorMes[0].Anio, stats.IngresosPorMes[0].Mes, stats.IngresosPorMes[0].TotalCOP));
        Assert.Equal((2025, 12, 180_000m), (stats.IngresosPorMes[2].Anio, stats.IngresosPorMes[2].Mes, stats.IngresosPorMes[2].TotalCOP));
        Assert.Equal((2026, 3, 250_000m), (stats.IngresosPorMes[^1].Anio, stats.IngresosPorMes[^1].Mes, stats.IngresosPorMes[^1].TotalCOP));
        Assert.Equal(530_000m, stats.IngresosAnualesCOP);
        Assert.Equal(250_000m, stats.IngresosMesCOP);
    }

    [Fact]
    public void ApprovedPaymentsInRange_SoloIncluyePagosAprobadosDentroDelRangoYSinEliminados()
    {
        using var context = new SportifyDbContext(
            new DbContextOptionsBuilder<SportifyDbContext>().UseMySQL("Server=localhost;Database=sin_conexion").Options);

        var sql = DashboardRepository.ApprovedPaymentsInRange(
            context,
            new DateTime(2025, 4, 1),
            new DateTime(2026, 4, 1)).ToQueryString();

        Assert.Contains("APROBADO", sql);
        Assert.Contains("EliminadoEn", sql);
        Assert.Contains("FechaPago", sql);
    }

    [Fact]
    public async Task GetAlertsDetailAsync_CoincideUnoAUnoConConteosDelDashboardYFiltraPorTipo()
    {
        var clock = new Mock<IColombiaClock>();
        // 10 de noviembre -> cuotas que terminaron el 31 de octubre se pagan hasta el 15 de noviembre (faltan 5 días <= 7)
        var ahora = new DateTime(2026, 11, 10, 10, 0, 0, DateTimeKind.Unspecified);
        clock.Setup(c => c.Now).Returns(ahora);

        var miembroMora = new Usuario { Id = 10, Nombre = "Ana", Apellido = "Mora", Activo = true, AutorizadoEntrenarEnMora = true };
        var miembroPorVencer = new Usuario { Id = 11, Nombre = "Luis", Apellido = "Pronto", Activo = true };
        var miembroInasistente = new Usuario { Id = 12, Nombre = "Carlos", Apellido = "Ausente", Activo = true, SedeId = 2, Categoria = "MAYORES" };

        var membresias = new List<Membresia>
        {
            new()
            {
                Id = 101,
                UsuarioId = 10,
                Usuario = miembroMora,
                Estado = EstadoMembresia.ACTIVA,
                FechaInicio = new DateTime(2026, 8, 1),
                FechaFin = new DateTime(2026, 8, 31),
                PlanMembresia = new PlanMembresia { Nombre = "Plan Club", PrecioCOP = 100_000m, DuracionDias = 30 }
            },
            new()
            {
                Id = 102,
                UsuarioId = 11,
                Usuario = miembroPorVencer,
                Estado = EstadoMembresia.ACTIVA,
                FechaInicio = new DateTime(2026, 10, 1),
                FechaFin = new DateTime(2026, 10, 31),
                PlanMembresia = new PlanMembresia { Nombre = "Plan Escuela", PrecioCOP = 80_000m, DuracionDias = 30 }
            }
        };

        var pagoPendiente = new Pago
        {
            Id = 501,
            UsuarioId = 11,
            Usuario = miembroPorVencer,
            TipoPago = TipoPago.MENSUALIDAD_TOTAL,
            MontoCOP = 80_000m,
            Estado = EstadoPago.PENDIENTE,
            FechaPago = ahora.AddHours(-2),
            Comprobante = new ComprobantePago { PagoId = 501, RutaArchivo = "receipts/p501.pdf" }
        };

        var mockRepo = new Mock<IDashboardRepository>();
        mockRepo.Setup(r => r.GetActiveMembersMembershipsAsync()).ReturnsAsync(membresias);
        mockRepo.Setup(r => r.GetActiveMembersSettlementsAsync()).ReturnsAsync([]);
        mockRepo.Setup(r => r.CountActiveMembersWithoutAttendanceSinceAsync(It.IsAny<DateTime>())).ReturnsAsync(1);
        mockRepo.Setup(r => r.GetActiveMembersWithoutAttendanceSinceAsync(It.IsAny<DateTime>()))
            .ReturnsAsync([(miembroInasistente, ahora.AddDays(-25))]);
        mockRepo.Setup(r => r.CountPaymentsByStatusAsync(EstadoPago.PENDIENTE, It.IsAny<DateTime?>(), It.IsAny<DateTime?>())).ReturnsAsync(1);
        mockRepo.Setup(r => r.GetPendingPaymentsForReviewAsync()).ReturnsAsync([pagoPendiente]);
        mockRepo.Setup(r => r.GetMonthlyApprovedPaymentsSinceAsync(It.IsAny<DateTime>(), It.IsAny<DateTime?>())).ReturnsAsync([]);
        mockRepo.Setup(r => r.GetMonthlyNewUsersSinceAsync(It.IsAny<DateTime>())).ReturnsAsync([]);
        mockRepo.Setup(r => r.GetMembershipsGroupedByStatusAsync()).ReturnsAsync([]);

        var service = new DashboardService(mockRepo.Object, clock.Object);
        var stats = await service.GetStatsAsync();
        var detail = await service.GetAlertsDetailAsync();

        Assert.Equal(stats.AlertasAccionables.MiembrosSinAsistencia21Dias, detail.Resumen.MiembrosSinAsistencia21Dias);
        Assert.Equal(stats.AlertasAccionables.MembresiasPorVencer7Dias, detail.Resumen.MembresiasPorVencer7Dias);
        Assert.Equal(stats.AlertasAccionables.DeportistasEnMora, detail.Resumen.DeportistasEnMora);
        Assert.Equal(stats.AlertasAccionables.PagosPendientesRevision, detail.Resumen.PagosPendientesRevision);

        var ausente = Assert.Single(detail.SinAsistencia21Dias);
        Assert.Equal(12, ausente.UsuarioId);
        Assert.Equal(25, ausente.DiasSinAsistir);

        var pronto = Assert.Single(detail.CuotasPorVencer7Dias);
        Assert.Equal(102, pronto.MembresiaId);
        Assert.Equal(80_000m, pronto.PorPagarCOP);
        Assert.Equal(5, pronto.DiasRestantes);

        var mora = Assert.Single(detail.DeportistasEnMora);
        Assert.Equal(10, mora.UsuarioId);
        Assert.True(mora.AutorizadoEntrenarEnMora);
        Assert.True(mora.DeudaAcumuladaCOP >= 200_000m);

        var pago = Assert.Single(detail.PagosPendientesRevision);
        Assert.Equal(501, pago.PagoId);
        Assert.True(pago.TieneComprobante);

        var soloMora = await service.GetAlertsDetailAsync("en-mora");
        Assert.Equal("en-mora", soloMora.TipoFiltro);
        Assert.Single(soloMora.DeportistasEnMora);
        Assert.Empty(soloMora.SinAsistencia21Dias);
        Assert.Empty(soloMora.CuotasPorVencer7Dias);
        Assert.Empty(soloMora.PagosPendientesRevision);

        await Assert.ThrowsAsync<ArgumentException>(() => service.GetAlertsDetailAsync("desconocido"));
    }

    [Fact]
    public async Task GetLiveMetricsAsync_ConRangoDeFechas_FiltraYEntregaSerieMensualYMontoPendienteReales()
    {
        var clock = new Mock<IColombiaClock>();
        clock.Setup(c => c.Now).Returns(new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Unspecified));

        DateTime? captDesde = null, captHasta = null;
        var mockRepo = new Mock<IDashboardRepository>();
        mockRepo.Setup(r => r.GetMembershipsGroupedByStatusAsync()).ReturnsAsync(
        [
            (EstadoMembresia.ACTIVA, 6),
            (EstadoMembresia.VENCIDA, 2)
        ]);
        mockRepo.Setup(r => r.SumAllApprovedPaymentsAsync(It.IsAny<DateTime?>(), It.IsAny<DateTime?>()))
            .Callback<DateTime?, DateTime?>((d, h) => { captDesde = d; captHasta = h; })
            .ReturnsAsync(420_000m);
        mockRepo.Setup(r => r.CountPaymentsByStatusAsync(EstadoPago.PENDIENTE, It.IsAny<DateTime?>(), It.IsAny<DateTime?>())).ReturnsAsync(2);
        mockRepo.Setup(r => r.SumPaymentsByStatusAsync(EstadoPago.PENDIENTE, It.IsAny<DateTime?>(), It.IsAny<DateTime?>())).ReturnsAsync(150_000m);
        mockRepo.Setup(r => r.CountPaymentsByStatusAsync(EstadoPago.RECHAZADO, It.IsAny<DateTime?>(), It.IsAny<DateTime?>())).ReturnsAsync(1);
        mockRepo.Setup(r => r.CountScheduledTrainingsAsync(It.IsAny<DateTime>())).ReturnsAsync(4);
        mockRepo.Setup(r => r.CountActiveCompetitionsAsync(It.IsAny<DateTime>())).ReturnsAsync(1);
        mockRepo.Setup(r => r.GetAttendanceTotalsAsync(It.IsAny<DateTime?>(), It.IsAny<DateTime?>())).ReturnsAsync((18, 20));
        mockRepo.Setup(r => r.GetMonthlyApprovedPaymentsSinceAsync(It.IsAny<DateTime>(), It.IsAny<DateTime?>()))
            .ReturnsAsync([(2026, 10, 120_000m), (2026, 12, 300_000m)]);

        var service = new DashboardService(mockRepo.Object, clock.Object);
        var metrics = await service.GetLiveMetricsAsync(new DateOnly(2026, 10, 1), new DateOnly(2026, 12, 2));

        Assert.Equal(new DateTime(2026, 10, 1), captDesde);
        Assert.Equal(new DateTime(2026, 12, 3), captHasta);
        Assert.Equal(420_000m, metrics.IngresosTotalesAprobados);
        Assert.Equal(150_000m, metrics.MontoPendienteRevision);
        Assert.Equal(1, metrics.PagosRechazados);
        Assert.Equal(90.0m, metrics.TasaAsistenciaPromedio);
        Assert.Equal(3, metrics.IngresosPorMes.Count);
        Assert.Equal(120_000m, metrics.IngresosPorMes[0].TotalCOP);
        Assert.Equal(0m, metrics.IngresosPorMes[1].TotalCOP);
        Assert.Equal(300_000m, metrics.IngresosPorMes[2].TotalCOP);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.GetLiveMetricsAsync(new DateOnly(2026, 12, 10), new DateOnly(2026, 10, 1)));
    }
}
