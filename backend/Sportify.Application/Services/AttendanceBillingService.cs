using Sportify.Application.DTOs.Payments;
using Sportify.Application.Interfaces;
using Sportify.Application.Security;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Domain.Rules;
using Sportify.Domain.Time;

namespace Sportify.Application.Services;

public class AttendanceBillingService : IAttendanceBillingService
{
    public const int FullMonthMinAttendances = 16; // >= 16 cobra 100%, <= 15 cobra 50%
    public const decimal DefaultBasePlanPriceCOP = 50_000m;

    private readonly IAttendanceBillingRepository _repository;
    private readonly IMemberAccountLock _accountLock;
    private readonly IMemberCreditService? _creditService;

    public AttendanceBillingService(
        IAttendanceBillingRepository repository,
        IMemberAccountLock? accountLock = null,
        IMemberCreditService? creditService = null)
    {
        _repository = repository;
        _accountLock = accountLock ?? NoMemberAccountLock.Instance;
        _creditService = creditService;
    }

    public static (string TipoSugerido, decimal MontoSugeridoCOP, decimal MontoCasoEspecialCOP) CalculateSuggestedBilling(
        decimal precioBasePlanCOP,
        int asistenciasEfectivas)
    {
        var basePrice = precioBasePlanCOP > 0 ? precioBasePlanCOP : DefaultBasePlanPriceCOP;
        var dias = Math.Max(0, asistenciasEfectivas);

        var tipoSugerido = dias >= FullMonthMinAttendances ? "COMPLETO" : "MITAD";
        var montoSugerido = dias >= FullMonthMinAttendances
            ? basePrice
            : Math.Round(basePrice * 0.5m, 2);

        var montoCasoEspecial = Math.Round((basePrice / 30m) * dias, 2);

        return (tipoSugerido, montoSugerido, montoCasoEspecial);
    }

    public async Task<IEnumerable<AttendanceBillingAuditItemDto>> GetMonthlyAuditAsync(
        int year,
        int month,
        string? search = null,
        string? categoria = null,
        int? usuarioId = null)
    {
        var miembros = await _repository.GetActiveMembersWithMembershipsAsync();
        var asistencias = await _repository.GetAttendancesByMonthAsync(year, month);
        var liquidaciones = await _repository.GetLiquidacionesByMonthAsync(year, month);

        if (usuarioId.HasValue)
        {
            miembros = miembros.Where(m => m.Id == usuarioId.Value).ToList();
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            miembros = miembros.Where(m =>
                $"{m.Nombre} {m.Apellido}".Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (m.NumeroDocumento != null && m.NumeroDocumento.Contains(term, StringComparison.OrdinalIgnoreCase))).ToList();
        }

        var items = miembros.Select(u =>
        {
            var asistenciasUsuario = asistencias.Where(a => a.UsuarioId == u.Id).ToList();
            var liquidacionGuardada = liquidaciones.FirstOrDefault(l => l.UsuarioId == u.Id);
            return BuildAuditItem(u, year, month, asistenciasUsuario, liquidacionGuardada);
        });

        if (!string.IsNullOrWhiteSpace(categoria))
        {
            var normCat = categoria.Trim().ToUpperInvariant();
            items = items.Where(i => string.Equals(i.Categoria, normCat, StringComparison.OrdinalIgnoreCase));
        }

        return items.OrderByDescending(i => i.AsistenciasEfectivas).ThenBy(i => i.NombreCompleto).ToList();
    }

    /// <summary>Con la cuenta bloqueada: liquidar cambia el valor de una cuota que otro podría estar aprobando.</summary>
    public Task<AttendanceBillingAuditItemDto> SettleMonthlyBillingAsync(
        int liquidadoPorId,
        SettleMonthlyAttendanceDto dto) =>
        _accountLock.ForMemberAsync(dto.UsuarioId, () => SettleLockedAsync(liquidadoPorId, dto));

    private async Task<AttendanceBillingAuditItemDto> SettleLockedAsync(
        int liquidadoPorId,
        SettleMonthlyAttendanceDto dto)
    {
        var miembros = await _repository.GetActiveMembersWithMembershipsAsync();
        var miembro = miembros.FirstOrDefault(u => u.Id == dto.UsuarioId)
            ?? throw new KeyNotFoundException($"El miembro con Id={dto.UsuarioId} no existe o no está activo.");

        var asistencias = await _repository.GetAttendancesByMonthAsync(dto.Anio, dto.Mes);
        var asistenciasUsuario = asistencias.Where(a => a.UsuarioId == dto.UsuarioId).ToList();

        // Solo cuentan PRESENTE y TARDE para cobro
        var diasEfectivos = asistenciasUsuario.Count(a =>
            a.Estado is EstadoAsistencia.PRESENTE or EstadoAsistencia.TARDE);

        var requestedType = string.IsNullOrWhiteSpace(dto.TipoLiquidacion)
            ? "AUTOMATICO"
            : dto.TipoLiquidacion.Trim().ToUpperInvariant();

        var membresia = MembershipDebtRules.ResolveMembershipForMonth(
            miembro.Membresias, dto.Anio, dto.Mes, casoEspecial: requestedType == MembershipDebtRules.SpecialCaseSettlement);

        var precioBase = membresia?.PlanMembresia?.PrecioCOP ?? DefaultBasePlanPriceCOP;
        var (tipoSugerido, montoSugerido, montoCasoEspecial) = CalculateSuggestedBilling(precioBase, diasEfectivos);

        string tipoAplicado;
        decimal montoAplicado;

        if (requestedType == "AUTOMATICO")
        {
            tipoAplicado = tipoSugerido;
            montoAplicado = montoSugerido;
        }
        else if (requestedType == "COMPLETO")
        {
            tipoAplicado = "COMPLETO";
            montoAplicado = precioBase;
        }
        else if (requestedType == "MITAD")
        {
            tipoAplicado = "MITAD";
            montoAplicado = Math.Round(precioBase * 0.5m, 2);
        }
        else if (requestedType == MembershipDebtRules.SpecialCaseSettlement)
        {
            if (string.IsNullOrWhiteSpace(dto.Observacion) || dto.Observacion.Trim().Length < 5)
            {
                throw new InvalidOperationException(
                    "El Caso Especial de liquidación exige obligatoriamente una observación explicativa (mínimo 5 caracteres).");
            }

            tipoAplicado = MembershipDebtRules.SpecialCaseSettlement;
            montoAplicado = montoCasoEspecial;
        }
        else
        {
            throw new ArgumentException($"Tipo de liquidación '{dto.TipoLiquidacion}' no válido. Use COMPLETO, MITAD, CASO_ESPECIAL o AUTOMATICO.");
        }

        var cleanObservacion = XssSanitizer.ValidateAndSanitizeOptional(dto.Observacion, nameof(dto.Observacion));

        var liquidacion = new LiquidacionMensual
        {
            UsuarioId = miembro.Id,
            MembresiaId = membresia?.Id,
            Anio = dto.Anio,
            Mes = dto.Mes,
            DiasAsistidos = diasEfectivos,
            PrecioBasePlanCOP = precioBase,
            TipoLiquidacion = tipoAplicado,
            MontoLiquidadoCOP = montoAplicado,
            Observacion = cleanObservacion,
            LiquidadoPorId = liquidadoPorId,
            FechaLiquidacion = ColombiaClock.Now
        };

        var saved = await _repository.UpsertLiquidacionAsync(liquidacion);

        // Si la cuota quedó valiendo menos que lo ya abonado, queda paga y lo que sobra es saldo a favor
        if (_creditService is not null)
            await _creditService.ReviewAdvancesAsync(miembro.Id, liquidadoPorId);

        return BuildAuditItem(miembro, dto.Anio, dto.Mes, asistenciasUsuario, saved);
    }

    private static AttendanceBillingAuditItemDto BuildAuditItem(
        Usuario u,
        int year,
        int month,
        List<Asistencia> asistenciasUsuario,
        LiquidacionMensual? liquidacionGuardada)
    {
        var totalPresente = asistenciasUsuario.Count(a => a.Estado == EstadoAsistencia.PRESENTE);
        var totalTarde = asistenciasUsuario.Count(a => a.Estado == EstadoAsistencia.TARDE);
        var totalAusente = asistenciasUsuario.Count(a => a.Estado == EstadoAsistencia.AUSENTE);
        var totalExcusa = asistenciasUsuario.Count(a => a.Estado == EstadoAsistencia.EXCUSA);

        // Solo PRESENTE y TARDE cuentan para cobro
        var efectivas = totalPresente + totalTarde;

        // La del mes ya liquidado es la que quedó guardada; si no, la que el deportista tenía ese mes
        var membresia = u.Membresias?.FirstOrDefault(m => m.Id == liquidacionGuardada?.MembresiaId)
            ?? MembershipDebtRules.ResolveMembershipForMonth(u.Membresias, year, month);

        var planNombre = membresia?.PlanMembresia?.Nombre ?? "Plan Mensual";
        var precioBase = membresia?.PlanMembresia?.PrecioCOP ?? DefaultBasePlanPriceCOP;
        var (tipoSugerido, montoSugerido, montoCasoEspecial) = CalculateSuggestedBilling(precioBase, efectivas);

        var modalidad = SportifyCategoryRules.ResolveModalityFromSede(u.SedeId, u.Sede?.Nombre);
        var categoria = !string.IsNullOrWhiteSpace(u.Categoria)
            ? u.Categoria
            : (modalidad == SportifyCategoryRules.ModalidadClub
                ? SportifyCategoryRules.ResolveClubCategoryByBirthDate(u.FechaNacimiento)
                : "PRINCIPIANTE");
        var (numDoc, _) = SportifyCategoryRules.NormalizeOrGenerateProvisionalDocument(u.NumeroDocumento, u.Id);

        return new AttendanceBillingAuditItemDto
        {
            UsuarioId = u.Id,
            NombreCompleto = $"{u.Nombre} {u.Apellido}".Trim(),
            TipoDocumento = string.IsNullOrWhiteSpace(u.TipoDocumento) ? "CC" : u.TipoDocumento,
            NumeroDocumento = numDoc,
            Modalidad = modalidad,
            Categoria = categoria,
            MembresiaId = membresia?.Id,
            PlanNombre = planNombre,
            PrecioBasePlanCOP = precioBase,
            Anio = year,
            Mes = month,
            AsistenciasEfectivas = efectivas,
            TotalPresente = totalPresente,
            TotalTarde = totalTarde,
            TotalAusente = totalAusente,
            TotalExcusa = totalExcusa,
            TipoLiquidacionSugerida = tipoSugerido,
            MontoSugeridoCOP = montoSugerido,
            MontoCasoEspecialSugeridoCOP = montoCasoEspecial,
            LiquidacionGuardadaId = liquidacionGuardada?.Id,
            EstadoLiquidacionActual = liquidacionGuardada is not null ? "LIQUIDADA" : "SUGERIDA",
            TipoLiquidacionAplicada = liquidacionGuardada?.TipoLiquidacion ?? tipoSugerido,
            MontoFinalCobrarCOP = liquidacionGuardada?.MontoLiquidadoCOP ?? montoSugerido,
            ObservacionLiquidacion = liquidacionGuardada?.Observacion,
            FechaLiquidacion = liquidacionGuardada?.FechaLiquidacion
        };
    }
}
