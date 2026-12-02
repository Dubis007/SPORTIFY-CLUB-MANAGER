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

    private static readonly string[] ValidAlertTypes =
    [
        "sin-asistencia",
        "por-vencer",
        "en-mora",
        "pagos-pendientes"
    ];

    public async Task<DashboardAlertsDetailDto> GetAlertsDetailAsync(string? tipo = null)
    {
        string? normalizedTipo = null;
        if (!string.IsNullOrWhiteSpace(tipo))
        {
            normalizedTipo = tipo.Trim().ToLowerInvariant();
            if (!ValidAlertTypes.Contains(normalizedTipo))
            {
                throw new ArgumentException(
                    $"Tipo de alerta '{tipo}' no válido. Valores permitidos: {string.Join(", ", ValidAlertTypes)}.",
                    nameof(tipo));
            }
        }

        var ahora = _clock.Now;
        var inasistentes = await _dashboardRepository.GetActiveMembersWithoutAttendanceSinceAsync(
            ahora.AddDays(-DiasAlertaInasistencia)) ?? [];
        var membresias = await _dashboardRepository.GetActiveMembersMembershipsAsync() ?? [];
        var liquidaciones = await _dashboardRepository.GetActiveMembersSettlementsAsync() ?? [];
        var pagosPendientes = await _dashboardRepository.GetPendingPaymentsForReviewAsync() ?? [];

        var (_, enMoraItems, porVencerItems) = EvaluateAccountAlerts(membresias, liquidaciones, ahora);

        var sinAsistenciaItems = inasistentes.Select(entry =>
        {
            var u = entry.Usuario;
            var modalidad = SportifyCategoryRules.ResolveModalityFromSede(u.SedeId, u.Sede?.Nombre);
            var (numDoc, _) = SportifyCategoryRules.NormalizeOrGenerateProvisionalDocument(u.NumeroDocumento, u.Id);
            return new InactiveAttendanceAlertItemDto
            {
                UsuarioId = u.Id,
                NombreCompleto = $"{u.Nombre} {u.Apellido}".Trim(),
                NumeroDocumento = numDoc,
                Modalidad = modalidad,
                Categoria = SportifyCategoryRules.ResolveMemberCategory(u),
                UltimaAsistencia = entry.UltimaAsistencia,
                DiasSinAsistir = entry.UltimaAsistencia.HasValue
                    ? Math.Max(0, (int)(ahora.Date - entry.UltimaAsistencia.Value.Date).TotalDays)
                    : null
            };
        }).ToList();

        var pagosPendientesItems = pagosPendientes.Select(p => new PendingPaymentAlertItemDto
        {
            PagoId = p.Id,
            UsuarioId = p.UsuarioId,
            NombreUsuario = p.Usuario is not null ? $"{p.Usuario.Nombre} {p.Usuario.Apellido}".Trim() : string.Empty,
            TipoPago = p.TipoPago.ToString(),
            MontoCOP = p.MontoCOP,
            FechaPago = p.FechaPago,
            TieneComprobante = p.Comprobante != null
        }).ToList();

        return new DashboardAlertsDetailDto
        {
            GeneradoEn = ahora,
            TipoFiltro = normalizedTipo,
            Resumen = new DashboardAlertsDto
            {
                MiembrosSinAsistencia21Dias = sinAsistenciaItems.Count,
                MembresiasPorVencer7Dias = porVencerItems.Count,
                DeportistasEnMora = enMoraItems.Count,
                PagosPendientesRevision = pagosPendientesItems.Count
            },
            SinAsistencia21Dias = normalizedTipo is null or "sin-asistencia" ? sinAsistenciaItems : [],
            CuotasPorVencer7Dias = normalizedTipo is null or "por-vencer" ? porVencerItems : [],
            DeportistasEnMora = normalizedTipo is null or "en-mora" ? enMoraItems : [],
            PagosPendientesRevision = normalizedTipo is null or "pagos-pendientes" ? pagosPendientesItems : []
        };
    }

    /// <summary>
    /// Con las mismas reglas del carnet y de la cartera (<see cref="MembershipDebtRules"/>). El estado guardado no sirve:
    /// una membresía en mora sigue ACTIVA hasta que alguien la marca VENCIDA a mano.
    /// </summary>
    private static (int AlDia, int EnMora, int PorPagarPronto) CountByAccountStatus(
        IReadOnlyList<Membresia> membresias, IReadOnlyList<LiquidacionMensual> liquidaciones, DateTime ahora)
    {
        var (alDia, enMora, porPagarPronto) = EvaluateAccountAlerts(membresias, liquidaciones, ahora);
        return (alDia, enMora.Count, porPagarPronto.Count);
    }

    private static (int AlDia, List<OverdueMemberAlertItemDto> EnMora, List<DueSoonAlertItemDto> PorPagarPronto) EvaluateAccountAlerts(
        IReadOnlyList<Membresia> membresias, IReadOnlyList<LiquidacionMensual> liquidaciones, DateTime ahora)
    {
        int alDia = 0;
        var enMora = new List<OverdueMemberAlertItemDto>();
        var porPagarPronto = new List<DueSoonAlertItemDto>();
        var liquidacionesPorTitular = liquidaciones.ToLookup(l => l.UsuarioId);

        foreach (var titular in membresias.GroupBy(m => m.UsuarioId))
        {
            var suyas = titular.ToList();
            var susLiquidaciones = liquidacionesPorTitular[titular.Key].ToList();
            var evaluaciones = suyas
                .Select(m => (Membresia: m, Deuda: MembershipDebtRules.Evaluate(m, suyas, [], susLiquidaciones, ahora)))
                .ToList();

            var usuario = suyas.Select(m => m.Usuario).FirstOrDefault(u => u is not null);
            var nombreTitular = usuario is not null ? $"{usuario.Nombre} {usuario.Apellido}".Trim() : string.Empty;

            if (suyas.Any(m => MembershipDebtRules.IsInGoodStanding(m, suyas, susLiquidaciones, ahora)))
                alDia++;

            var cuotasVencidasTotales = evaluaciones.Sum(e => e.Deuda.CuotasVencidas);
            if (cuotasVencidasTotales > 0)
            {
                enMora.Add(new OverdueMemberAlertItemDto
                {
                    UsuarioId = titular.Key,
                    NombreCompleto = nombreTitular,
                    CuotasVencidas = cuotasVencidasTotales,
                    DeudaAcumuladaCOP = evaluaciones.Sum(e => e.Deuda.DeudaCOP),
                    AutorizadoEntrenarEnMora = usuario?.AutorizadoEntrenarEnMora ?? false
                });
            }

            foreach (var item in evaluaciones)
            {
                var diasRestantes = (item.Deuda.FechaLimitePago.Date - ahora.Date).Days;
                if (item.Deuda.CuotasPorPagar > 0 && item.Deuda.CuotasVencidas == 0 && diasRestantes is >= 0 and <= DiasAlertaPorVencer)
                {
                    porPagarPronto.Add(new DueSoonAlertItemDto
                    {
                        UsuarioId = titular.Key,
                        NombreCompleto = nombreTitular,
                        MembresiaId = item.Membresia.Id,
                        Plan = item.Membresia.PlanMembresia?.Nombre ?? string.Empty,
                        CuotasPorPagar = item.Deuda.CuotasPorPagar,
                        PorPagarCOP = item.Deuda.PorPagarCOP,
                        FechaLimitePago = item.Deuda.FechaLimitePago,
                        DiasRestantes = diasRestantes
                    });
                }
            }
        }

        return (
            alDia,
            enMora.OrderByDescending(m => m.DeudaAcumuladaCOP).ThenBy(m => m.NombreCompleto).ToList(),
            porPagarPronto.OrderBy(p => p.DiasRestantes).ThenBy(p => p.NombreCompleto).ToList());
    }

    public async Task<DashboardLiveMetricsDto> GetLiveMetricsAsync(DateOnly? startDate = null, DateOnly? endDate = null)
    {
        if (startDate.HasValue && endDate.HasValue && startDate.Value > endDate.Value)
        {
            throw new ArgumentException("La fecha inicial no puede ser posterior a la fecha final.");
        }

        // Los entrenamientos, pagos y competencias se guardan en hora de Colombia
        var ahora = _clock.Now;
        DateTime? desde = startDate?.ToDateTime(TimeOnly.MinValue);
        DateTime? hastaExclusivo = endDate.HasValue && endDate.Value < DateOnly.MaxValue
            ? endDate.Value.AddDays(1).ToDateTime(TimeOnly.MinValue)
            : null;

        var membresiasAgrupadas = await _dashboardRepository.GetMembershipsGroupedByStatusAsync() ?? [];
        var ingresosTotales = await _dashboardRepository.SumAllApprovedPaymentsAsync(desde, hastaExclusivo);
        var pagosPendientes = await _dashboardRepository.CountPaymentsByStatusAsync(EstadoPago.PENDIENTE, desde, hastaExclusivo);
        var montoPendiente = await _dashboardRepository.SumPaymentsByStatusAsync(EstadoPago.PENDIENTE, desde, hastaExclusivo);
        var pagosRechazados = await _dashboardRepository.CountPaymentsByStatusAsync(EstadoPago.RECHAZADO, desde, hastaExclusivo);
        var entrenamientosProgramados = await _dashboardRepository.CountScheduledTrainingsAsync(ahora);
        var competenciasActivas = await _dashboardRepository.CountActiveCompetitionsAsync(ahora);
        var (presentCount, totalCount) = await _dashboardRepository.GetAttendanceTotalsAsync(desde, hastaExclusivo);

        var tasaAsistencia = totalCount > 0
            ? Math.Round((decimal)presentCount / totalCount * 100m, 1)
            : 0m;

        var finMesReferencia = endDate.HasValue
            ? new DateTime(endDate.Value.Year, endDate.Value.Month, 1, 0, 0, 0, DateTimeKind.Unspecified)
            : new DateTime(ahora.Year, ahora.Month, 1, 0, 0, 0, DateTimeKind.Unspecified);
        var inicioMesSerie = startDate.HasValue
            ? new DateTime(startDate.Value.Year, startDate.Value.Month, 1, 0, 0, 0, DateTimeKind.Unspecified)
            : finMesReferencia.AddMonths(-(MesesSerieCorta - 1));
        if (inicioMesSerie > finMesReferencia)
            inicioMesSerie = finMesReferencia;

        var mesesSerie = BuildMonthSequence(inicioMesSerie, finMesReferencia, maxMonths: 24);
        var serieDesde = desde ?? mesesSerie[0];
        var serieHasta = hastaExclusivo ?? finMesReferencia.AddMonths(1);
        var ingresosMensualesRaw = await _dashboardRepository.GetMonthlyApprovedPaymentsSinceAsync(serieDesde, serieHasta) ?? [];
        var ingresosPorAnioMes = ingresosMensualesRaw
            .GroupBy(g => (g.Year, g.Month))
            .ToDictionary(g => g.Key, g => g.Sum(x => x.TotalCOP));

        var serieMensual = mesesSerie.Select(m => new IngresoMensualDto
        {
            Anio = m.Year,
            Mes = m.Month,
            TotalCOP = ingresosPorAnioMes.GetValueOrDefault((m.Year, m.Month), 0m)
        }).ToList();

        return new DashboardLiveMetricsDto
        {
            MiembrosActivos = membresiasAgrupadas.FirstOrDefault(g => g.Estado == EstadoMembresia.ACTIVA).Count,
            MembresiasVencidas = membresiasAgrupadas.FirstOrDefault(g => g.Estado == EstadoMembresia.VENCIDA).Count,
            MembresiasPendientes = membresiasAgrupadas.FirstOrDefault(g => g.Estado == EstadoMembresia.PENDIENTE).Count,
            IngresosTotalesAprobados = ingresosTotales,
            PagosPendientesRevision = pagosPendientes,
            MontoPendienteRevision = montoPendiente,
            PagosRechazados = pagosRechazados,
            EntrenamientosProgramados = entrenamientosProgramados,
            CompetenciasActivas = competenciasActivas,
            TasaAsistenciaPromedio = tasaAsistencia,
            FechaInicioAplicada = startDate,
            FechaFinAplicada = endDate,
            IngresosPorMes = serieMensual
        };
    }

    private static List<DateTime> BuildMonthSequence(DateTime inicioMes, DateTime finMes, int maxMonths)
    {
        var totalMeses = ((finMes.Year - inicioMes.Year) * 12) + (finMes.Month - inicioMes.Month) + 1;
        if (totalMeses > maxMonths)
        {
            inicioMes = finMes.AddMonths(-(maxMonths - 1));
            totalMeses = maxMonths;
        }

        return Enumerable.Range(0, Math.Max(1, totalMeses))
            .Select(i => inicioMes.AddMonths(i))
            .ToList();
    }
}
