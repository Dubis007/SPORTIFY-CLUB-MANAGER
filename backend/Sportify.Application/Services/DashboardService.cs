using Sportify.Application.DTOs.Dashboard;
using Sportify.Application.Interfaces;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Domain.Rules;

namespace Sportify.Application.Services;

public class DashboardService : IDashboardService
{
    private const int MesesSerieCorta = 6;
    private const int MesesSerieAnual = 12;
    private const int DiasAlertaInasistencia = 21;
    private const int DiasAlertaPorVencer = 7;

    private readonly IDashboardRepository _dashboardRepository;
    private readonly IColombiaClock _clock;

    public DashboardService(IDashboardRepository dashboardRepository, IColombiaClock? clock = null)
    {
        _dashboardRepository = dashboardRepository;
        _clock = clock ?? new SystemColombiaClock();
    }

    public async Task<DashboardStatsDto> GetStatsAsync()
    {
        var ahora = _clock.Now;
        var inicioMes = new DateTime(ahora.Year, ahora.Month, 1, 0, 0, 0, DateTimeKind.Unspecified);
        var finMesSiguiente = inicioMes.AddMonths(1);
        var inicioSerie6 = inicioMes.AddMonths(-(MesesSerieCorta - 1));
        var inicioSerie12 = inicioMes.AddMonths(-(MesesSerieAnual - 1));

        var usuariosActivos = await _dashboardRepository.CountActiveUsersAsync();
        var totalMiembrosDeportivos = await _dashboardRepository.CountActiveSportMembersAsync();
        var pagosPendientes = await _dashboardRepository.CountPaymentsByStatusAsync(EstadoPago.PENDIENTE);
        var ingresosMes = await _dashboardRepository.SumApprovedPaymentsSinceAsync(inicioMes, finMesSiguiente);
        var ingresosAgrupados12 = await _dashboardRepository.GetMonthlyApprovedPaymentsSinceAsync(inicioSerie12, finMesSiguiente);
        var usuariosAgrupados6 = await _dashboardRepository.GetMonthlyNewUsersSinceAsync(inicioSerie6);
        var membresiasAgrupadas = await _dashboardRepository.GetMembershipsGroupedByStatusAsync();

        var sinAsistencia21Dias = await _dashboardRepository.CountActiveMembersWithoutAttendanceSinceAsync(
            ahora.AddDays(-DiasAlertaInasistencia));
        var (miembrosAlDia, deportistasEnMora, porPagar7Dias) = CountByAccountStatus(
            await _dashboardRepository.GetActiveMembersMembershipsAsync(),
            await _dashboardRepository.GetActiveMembersSettlementsAsync(),
            ahora);

        var meses12 = Enumerable.Range(0, MesesSerieAnual).Select(i => inicioSerie12.AddMonths(i)).ToList();
        var meses6 = Enumerable.Range(0, MesesSerieCorta).Select(i => inicioSerie6.AddMonths(i)).ToList();

        var ingresosPorAnioMes = ingresosAgrupados12
            .GroupBy(g => (g.Year, g.Month))
            .ToDictionary(g => g.Key, g => g.Sum(x => x.TotalCOP));

        var serieIngresos12 = meses12.Select(m => new IngresoMensualDto
        {
            Anio = m.Year,
            Mes = m.Month,
            TotalCOP = ingresosPorAnioMes.GetValueOrDefault((m.Year, m.Month), 0m)
        }).ToList();

        var serieIngresos6 = serieIngresos12.TakeLast(MesesSerieCorta).ToList();

        // Protección explícita contra división 0/0 (VID2-RNF-005): retorna 0% cuando no hay miembros deportivos.
        var tasaMembresiasAlDiaPct = totalMiembrosDeportivos > 0
            ? Math.Round((decimal)miembrosAlDia / totalMiembrosDeportivos * 100m, 1)
            : 0m;

        return new DashboardStatsDto
        {
            UsuariosActivos = usuariosActivos,
            MembresiasActivas = membresiasAgrupadas.FirstOrDefault(g => g.Estado == EstadoMembresia.ACTIVA).Count,
            MiembrosAlDia = miembrosAlDia,
            TotalMiembrosDeportivos = totalMiembrosDeportivos,
            TasaMembresiasAlDiaPct = tasaMembresiasAlDiaPct,
            IngresosMesCOP = ingresosMes,
            IngresosAnualesCOP = serieIngresos12.Sum(m => m.TotalCOP),
            PagosPendientes = pagosPendientes,
            IngresosPorMes = serieIngresos6,
            IngresosUltimos12Meses = serieIngresos12,
            NuevosUsuariosPorMes = meses6.Select(m => new UsuariosMensualDto
            {
                Anio = m.Year,
                Mes = m.Month,
                Cantidad = usuariosAgrupados6.FirstOrDefault(g => g.Year == m.Year && g.Month == m.Month).Count
            }).ToList(),
            MembresiasPorEstado = Enum.GetValues<EstadoMembresia>().Select(e => new MembresiasPorEstadoDto
            {
                Estado = e.ToString(),
                Cantidad = membresiasAgrupadas.FirstOrDefault(g => g.Estado == e).Count
            }).ToList(),
            AlertasAccionables = new DashboardAlertsDto
            {
                MiembrosSinAsistencia21Dias = sinAsistencia21Dias,
                MembresiasPorVencer7Dias = porPagar7Dias,
                DeportistasEnMora = deportistasEnMora,
                PagosPendientesRevision = pagosPendientes
            },
            GeneradoEn = ahora
        };
    }

    /// <summary>
    /// Con las mismas reglas del carnet y de la cartera. El estado guardado no sirve: una membresía en mora sigue ACTIVA
    /// hasta que alguien la marca VENCIDA a mano.
    /// </summary>
    private static (int AlDia, int EnMora, int PorPagarPronto) CountByAccountStatus(
        IReadOnlyList<Membresia> membresias, IReadOnlyList<LiquidacionMensual> liquidaciones, DateTime ahora)
    {
        int alDia = 0, enMora = 0, porPagarPronto = 0;
        var liquidacionesPorTitular = liquidaciones.ToLookup(l => l.UsuarioId);

        foreach (var titular in membresias.GroupBy(m => m.UsuarioId))
        {
            var suyas = titular.ToList();
            var susLiquidaciones = liquidacionesPorTitular[titular.Key].ToList();
            var cuentas = suyas.Select(m => MembershipDebtRules.Evaluate(m, suyas, [], susLiquidaciones, ahora)).ToList();

            if (suyas.Any(m => MembershipDebtRules.IsInGoodStanding(m, suyas, susLiquidaciones, ahora)))
                alDia++;
            if (cuentas.Any(c => c.CuotasVencidas > 0))
                enMora++;
            porPagarPronto += cuentas.Count(c => c.CuotasPorPagar > 0 && c.CuotasVencidas == 0
                && (c.FechaLimitePago.Date - ahora.Date).Days is >= 0 and <= DiasAlertaPorVencer);
        }

        return (alDia, enMora, porPagarPronto);
    }

    public async Task<DashboardLiveMetricsDto> GetLiveMetricsAsync()
    {
        // Los entrenamientos y las competencias se guardan en hora de Colombia
        var ahora = Sportify.Domain.Time.ColombiaClock.Now;
        var membresiasAgrupadas = await _dashboardRepository.GetMembershipsGroupedByStatusAsync();
        var ingresosTotales = await _dashboardRepository.SumAllApprovedPaymentsAsync();
        var pagosPendientes = await _dashboardRepository.CountPaymentsByStatusAsync(EstadoPago.PENDIENTE);
        var entrenamientosProgramados = await _dashboardRepository.CountScheduledTrainingsAsync(ahora);
        var competenciasActivas = await _dashboardRepository.CountActiveCompetitionsAsync(ahora);
        var (presentCount, totalCount) = await _dashboardRepository.GetAttendanceTotalsAsync();

        var tasaAsistencia = totalCount > 0
            ? Math.Round((decimal)presentCount / totalCount * 100m, 1)
            : 0m;

        return new DashboardLiveMetricsDto
        {
            MiembrosActivos = membresiasAgrupadas.FirstOrDefault(g => g.Estado == EstadoMembresia.ACTIVA).Count,
            MembresiasVencidas = membresiasAgrupadas.FirstOrDefault(g => g.Estado == EstadoMembresia.VENCIDA).Count,
            MembresiasPendientes = membresiasAgrupadas.FirstOrDefault(g => g.Estado == EstadoMembresia.PENDIENTE).Count,
            IngresosTotalesAprobados = ingresosTotales,
            PagosPendientesRevision = pagosPendientes,
            EntrenamientosProgramados = entrenamientosProgramados,
            CompetenciasActivas = competenciasActivas,
            TasaAsistenciaPromedio = tasaAsistencia
        };
    }
}
