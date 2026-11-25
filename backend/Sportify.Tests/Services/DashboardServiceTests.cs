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
        mockRepo.Setup(r => r.CountPaymentsByStatusAsync(EstadoPago.PENDIENTE)).ReturnsAsync(0);
        mockRepo.Setup(r => r.SumApprovedPaymentsSinceAsync(It.IsAny<DateTime>())).ReturnsAsync(0m);
        mockRepo.Setup(r => r.GetMonthlyApprovedPaymentsSinceAsync(It.IsAny<DateTime>()))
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
        mockRepo.Setup(r => r.CountPaymentsByStatusAsync(EstadoPago.PENDIENTE)).ReturnsAsync(2);
        mockRepo.Setup(r => r.SumApprovedPaymentsSinceAsync(It.IsAny<DateTime>())).ReturnsAsync(360000m);
        mockRepo.Setup(r => r.GetMonthlyApprovedPaymentsSinceAsync(It.IsAny<DateTime>()))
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
        Assert.DoesNotContain("FechaRegistro", sql);
    }

    [Fact]
    public async Task GetStatsAsync_AvisaDeLaCuotaQueSeDebePagarEnLosProximos7Dias()
    {
        var hoy = ColombiaClock.Today;
        var limite = MembershipDebtRules.UpcomingPaymentDeadline(hoy);
        var mockRepo = new Mock<IDashboardRepository>();
        mockRepo.Setup(r => r.GetMonthlyApprovedPaymentsSinceAsync(It.IsAny<DateTime>())).ReturnsAsync([]);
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
        mockRepo.Setup(r => r.SumAllApprovedPaymentsAsync()).ReturnsAsync(480000m);
        mockRepo.Setup(r => r.CountPaymentsByStatusAsync(EstadoPago.PENDIENTE)).ReturnsAsync(1);
        mockRepo.Setup(r => r.CountScheduledTrainingsAsync(It.IsAny<DateTime>())).ReturnsAsync(5);
        mockRepo.Setup(r => r.CountActiveCompetitionsAsync(It.IsAny<DateTime>())).ReturnsAsync(2);
        mockRepo.Setup(r => r.GetAttendanceTotalsAsync()).ReturnsAsync((0, 0));

        var service = new DashboardService(mockRepo.Object);
        var metrics = await service.GetLiveMetricsAsync();

        Assert.Equal(4, metrics.MiembrosActivos);
        Assert.Equal(0, metrics.MembresiasVencidas);
        Assert.Equal(1, metrics.MembresiasPendientes);
        Assert.Equal(480000m, metrics.IngresosTotalesAprobados);
        Assert.Equal(0m, metrics.TasaAsistenciaPromedio);
    }
}
