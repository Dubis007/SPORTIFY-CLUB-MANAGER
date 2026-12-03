using Sportify.Application.DTOs;
using Sportify.Application.DTOs.Common;
using Sportify.Application.DTOs.Payments;
using Sportify.Application.Exceptions;
using Sportify.Application.Interfaces;
using Sportify.Application.Security;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Domain.Rules;
using Sportify.Domain.Time;

namespace Sportify.Application.Services;

/// <summary>Implementación del servicio de gestión de pagos, abonos, competencias y cartera en mora.</summary>
public class PaymentService : IPaymentService
{
    private readonly IPaymentRepository _paymentRepository;
    private readonly IFileStorageService _fileStorageService;
    private readonly IMemberAccountLock _accountLock;

    public PaymentService(
        IPaymentRepository paymentRepository,
        IFileStorageService fileStorageService,
        IMemberAccountLock? accountLock = null)
    {
        _paymentRepository = paymentRepository;
        _fileStorageService = fileStorageService;
        _accountLock = accountLock ?? NoMemberAccountLock.Instance;
    }

    /// <inheritdoc/>
    public async Task<PagedResult<PaymentDto>> GetPagedAsync(PaymentFilterDto filter)
    {
        var (pagos, total) = await _paymentRepository.GetPagedAsync(filter);
        return new PagedResult<PaymentDto>
        {
            Items = pagos.Select(MapToDto).ToList(),
            Page = filter.Page,
            PageSize = filter.PageSize,
            TotalCount = total
        };
    }

    public async Task<PaymentOptionsDto> GetOptionsAsync()
    {
        var members = await _paymentRepository.GetMembersForOptionsAsync();
        var membersDto = members.Select(u => new PaymentMemberOptionDto
        {
            Id = u.Id,
            Nombre = u.Nombre,
            Apellido = u.Apellido
        }).ToList();

        var memberships = await _paymentRepository.GetMembershipsForOptionsAsync();
        var membershipsDto = memberships.Select(m => new PaymentMembershipOptionDto
        {
            Id = m.Id,
            UsuarioId = m.UsuarioId,
            Estado = m.Estado,
            Plan = m.PlanMembresia?.Nombre,
            FechaInicio = m.FechaInicio,
            FechaFin = m.FechaFin
        }).ToList();

        return new PaymentOptionsDto
        {
            Members = membersDto,
            Memberships = membershipsDto
        };
    }

    private async Task<(Membresia? Membresia, Competencia? Competencia, string? CleanConcepto)> ValidatePaymentRulesAsync(
        int usuarioId,
        TipoPago tipoPago,
        int? membresiaId,
        int? competenciaId,
        string? descripcionConcepto,
        decimal montoCOP)
    {
        if (montoCOP < (decimal)MoneyLimits.MinPaymentCOP || montoCOP > (decimal)MoneyLimits.MaxCOP)
            throw new ArgumentException(MoneyLimits.PaymentMessage, nameof(montoCOP));

        // Las cuotas, los abonos y el saldo a favor están en pesos enteros, y la colilla y los reportes no muestran
        // centavos. El monto de una competencia lo define su costo oficial
        if (tipoPago != TipoPago.COMPETENCIA && montoCOP != decimal.Truncate(montoCOP))
            throw new InvalidOperationException("El monto debe ser un valor en pesos, sin centavos.");

        var cleanConcepto = XssSanitizer.ValidateAndSanitizeOptional(descripcionConcepto, nameof(descripcionConcepto));

        if (tipoPago == TipoPago.OTRO)
        {
            if (string.IsNullOrWhiteSpace(cleanConcepto))
            {
                throw new ArgumentException(
                    "Para pagos de tipo OTRO, el campo de descripción o concepto es estrictamente obligatorio.",
                    nameof(descripcionConcepto));
            }

            return (null, null, cleanConcepto);
        }

        if (tipoPago == TipoPago.COMPETENCIA)
        {
            if (!competenciaId.HasValue || competenciaId.Value <= 0)
            {
                throw new ArgumentException(
                    "Para pagos de competencia, el identificador CompetenciaId es obligatorio y no permite valores nulos.",
                    nameof(competenciaId));
            }

            var competencia = await _paymentRepository.GetCompetenciaByIdAsync(competenciaId.Value)
                ?? throw new KeyNotFoundException($"La competencia con Id={competenciaId.Value} no existe.");

            if (competencia.CostoInscripcionCOP > 0 && montoCOP != competencia.CostoInscripcionCOP)
            {
                throw new InvalidOperationException(
                    $"El monto enviado ({ColombianPesos.Format(montoCOP)} COP) no coincide con el costo oficial de inscripción a la competencia ({ColombianPesos.Format(competencia.CostoInscripcionCOP)} COP).");
            }

            return (null, competencia, cleanConcepto ?? $"Inscripción a competencia: {competencia.Nombre}");
        }

        // MENSUALIDAD_TOTAL o ABONO_PARCIAL
        if (!membresiaId.HasValue)
            return (null, null, cleanConcepto);

        // Antes se seguía con la membresía en null y el INSERT fallaba por la clave foránea: 500
        var membresia = await _paymentRepository.GetMembresiaByIdAsync(membresiaId.Value)
            ?? throw new KeyNotFoundException($"La membresía con Id={membresiaId.Value} no existe.");

        if (membresia.UsuarioId != 0 && usuarioId != 0 && membresia.UsuarioId != usuarioId)
        {
            throw new ForbiddenAccessException(
                "No se permite registrar o asociar pagos sobre una membresía perteneciente a otro usuario.");
        }

        // Sin el plan cargado ni tarifa pactada no hay valores contra los cuales validar el monto (como antes)
        if (membresia.PlanMembresia is null && membresia.PrecioPactadoCOP is null)
            return (membresia, null, cleanConcepto);

        var deuda = await EvaluateMembershipDebtAsync(membresia);

        if (!deuda.AdmitePagos)
        {
            throw new InvalidOperationException(
                "La membresía está cancelada o fue reemplazada y no tiene cuotas pendientes. El pago debe ir a la membresía vigente.");
        }

        // Los pagos cubren la cuota sin pagar más antigua: su valor es la liquidación de asistencias de ese mes o la
        // mensualidad pactada de la membresía, sin impuestos ni recargos
        if (tipoPago == TipoPago.MENSUALIDAD_TOTAL)
        {
            var precioPlanPactado = MembershipDebtRules.PlanPrice(membresia);
            if (montoCOP != deuda.ValorCuotaCOP && montoCOP != precioPlanPactado)
            {
                throw new InvalidOperationException(
                    $"El monto enviado ({ColombianPesos.Format(montoCOP)} COP) no coincide con el valor de la cuota pendiente ({ColombianPesos.Format(deuda.ValorCuotaCOP)} COP).");
            }
        }
        else if (tipoPago == TipoPago.ABONO_PARCIAL)
        {
            // El tope es lo que falta de esa cuota después de los abonos aprobados. Los que esperan revisión no descuentan:
            // si al aprobarlos se pasan del valor, lo que sobra queda como saldo a favor
            if (deuda.SaldoCuotaCOP <= 0)
            {
                throw new InvalidOperationException("La cuota pendiente ya quedó cubierta con abonos aprobados.");
            }

            if (montoCOP > deuda.SaldoCuotaCOP)
            {
                throw new InvalidOperationException(
                    $"El abono parcial ({ColombianPesos.Format(montoCOP)} COP) supera el saldo pendiente de la cuota ({ColombianPesos.Format(deuda.SaldoCuotaCOP)} COP).");
            }
        }

        return (membresia, null, cleanConcepto);
    }

    /// <summary>Mora de una membresía con sus pagos, las liquidaciones del titular y sus demás membresías.</summary>
    private async Task<MembershipDebt> EvaluateMembershipDebtAsync(Membresia membresia)
    {
        var pagosMembresia = await _paymentRepository.GetPaymentsByMembershipAsync(membresia.Id) ?? [];
        var liquidaciones = await _paymentRepository.GetLiquidacionesByUserAsync(membresia.UsuarioId) ?? [];
        var membresiasDelUsuario = await _paymentRepository.GetMembershipsByUserAsync(membresia.UsuarioId) ?? [];

        return MembershipDebtRules.Evaluate(membresia, membresiasDelUsuario, pagosMembresia, liquidaciones, ColombiaClock.Now);
    }

    /// <summary>
    /// Efecto de un pago aprobado sobre su membresía. MENSUALIDAD_TOTAL cubre la cuota sin pagar más antigua y
    /// ABONO_PARCIAL se acumula hasta completarla; COMPETENCIA y OTRO no la tocan. Antes, pagar una membresía vencida
    /// la reiniciaba desde hoy y borraba las demás cuotas vencidas. Lo que sobra queda como saldo a favor.
    /// </summary>
    private async Task<PaymentEffect> ApplyApprovedPaymentToMembershipAsync(Pago pago, Membresia membresia, DateTime now)
    {
        if (pago.TipoPago is not (TipoPago.MENSUALIDAD_TOTAL or TipoPago.ABONO_PARCIAL))
            return default;

        var liquidaciones = await _paymentRepository.GetLiquidacionesByUserAsync(membresia.UsuarioId) ?? [];
        var membresiasDelUsuario = await _paymentRepository.GetMembershipsByUserAsync(membresia.UsuarioId) ?? [];

        var efecto = MembershipDebtRules.ApplyApprovedPayment(
            membresia, pago.TipoPago, pago.MontoCOP, liquidaciones, membresiasDelUsuario, now);
        if (efecto.MembresiaCambio)
            membresia.ActualizadoEn = now;

        return efecto;
    }

    private async Task RecordSurplusAsync(Pago pago, Membresia membresia, PaymentEffect efecto, DateTime now)
    {
        if (efecto.SaldoFavorCOP > 0)
        {
            await _paymentRepository.AddCreditMovementAsync(
                MemberCreditService.BuildSurplus(membresia, pago, efecto, pago.AprobadoPorId, now));
        }
    }

    /// <summary>En los pagos manuales el titular lo elige el contador: un id inexistente terminaba en un 500.</summary>
    private async Task EnsureTitularExistsAsync(int usuarioId)
    {
        if (usuarioId <= 0 || !await _paymentRepository.UserExistsAsync(usuarioId))
            throw new KeyNotFoundException($"El usuario con Id={usuarioId} no existe.");
    }

    /// <summary>El pago y su efecto en la membresía se registran juntos, con la cuenta del titular bloqueada.</summary>
    public Task<PaymentDto> ManualRegisterAsync(int aprobadorId, ManualPaymentDto dto) =>
        _accountLock.ForMemberAsync(dto.UsuarioId, () => ManualRegisterLockedAsync(aprobadorId, dto));

    private async Task<PaymentDto> ManualRegisterLockedAsync(int aprobadorId, ManualPaymentDto dto)
    {
        await EnsureTitularExistsAsync(dto.UsuarioId);

        var (membresia, competencia, cleanConcepto) = await ValidatePaymentRulesAsync(
            dto.UsuarioId,
            dto.TipoPago,
            dto.MembresiaId,
            dto.CompetenciaId,
            dto.DescripcionConcepto,
            dto.MontoCOP);

        var now = ColombiaClock.Now;
        var pago = new Pago
        {
            UsuarioId = dto.UsuarioId,
            MembresiaId = dto.MembresiaId,
            CompetenciaId = dto.CompetenciaId,
            TipoPago = dto.TipoPago,
            DescripcionConcepto = cleanConcepto,
            MontoCOP = dto.MontoCOP,
            Estado = EstadoPago.APROBADO,
            FechaPago = now,
            FechaAprobacion = now,
            AprobadoPorId = aprobadorId
        };

        await _paymentRepository.CreateAsync(pago);

        // El pago manual nace aprobado y tiene el mismo efecto que aprobar uno enviado por el deportista. Antes solo
        // cambiaba el estado a ACTIVA: con la membresía vencida, FechaFin seguía en el pasado y el carnet quedaba INACTIVO
        PaymentEffect efecto = default;
        if (membresia is not null)
        {
            efecto = await ApplyApprovedPaymentToMembershipAsync(pago, membresia, now);
            if (efecto.MembresiaCambio)
                await _paymentRepository.UpdateMembresiaAsync(membresia);
            await RecordSurplusAsync(pago, membresia, efecto, now);
        }

        return MapToDto(pago, competencia?.Nombre, efecto.SaldoFavorCOP);
    }

    public async Task<PaymentReceiptResponseDto> ManualWithReceiptAsync(ManualPaymentWithReceiptDto dto)
    {
        if (dto.Archivo == null || dto.Archivo.Length == 0)
            throw new ArgumentException("Se requiere un archivo PDF/Imagen válido.", nameof(dto.Archivo));

        FileUploadValidator.EnsureValid(dto.Archivo);
        await EnsureTitularExistsAsync(dto.UsuarioId);

        var (_, competencia, cleanConcepto) = await ValidatePaymentRulesAsync(
            dto.UsuarioId,
            dto.TipoPago,
            dto.MembresiaId,
            dto.CompetenciaId,
            dto.DescripcionConcepto,
            dto.MontoCOP);

        var fileName = await _fileStorageService.SaveFileAsync(dto.Archivo, "receipts");
        var relativePath = Path.Combine("receipts", fileName).Replace("\\", "/");
        var now = ColombiaClock.Now;

        var pago = new Pago
        {
            UsuarioId = dto.UsuarioId,
            MembresiaId = dto.MembresiaId,
            CompetenciaId = dto.CompetenciaId,
            TipoPago = dto.TipoPago,
            DescripcionConcepto = cleanConcepto,
            MontoCOP = dto.MontoCOP,
            Estado = EstadoPago.PENDIENTE,
            FechaPago = now
        };
        await _paymentRepository.CreateAsync(pago);

        var comprobante = new ComprobantePago
        {
            PagoId = pago.Id,
            RutaArchivo = relativePath,
            NombreArchivo = Path.GetFileName(dto.Archivo.FileName),
            TipoMime = FileUploadValidator.ResolveContentType(dto.Archivo.FileName),
            TamanoBytes = dto.Archivo.Length,
            SubidoEn = now
        };
        await _paymentRepository.CreateComprobanteAsync(comprobante);

        return new PaymentReceiptResponseDto { Message = "Comprobante subido exitosamente y pago en estado PENDIENTE." };
    }

    /// <inheritdoc/>
    public Task<PaymentSummaryDto> GetSummaryAsync() => _paymentRepository.GetSummaryAsync();

    /// <inheritdoc/>
    public async Task<PaymentDto> CreateAsync(int usuarioId, CreatePaymentDto dto)
    {
        var (_, competencia, cleanConcepto) = await ValidatePaymentRulesAsync(
            usuarioId,
            dto.TipoPago,
            dto.MembresiaId,
            dto.CompetenciaId,
            dto.DescripcionConcepto,
            dto.MontoCOP);

        var pago = new Pago
        {
            UsuarioId = usuarioId,
            MembresiaId = dto.MembresiaId,
            CompetenciaId = dto.CompetenciaId,
            TipoPago = dto.TipoPago,
            DescripcionConcepto = cleanConcepto,
            MontoCOP = dto.MontoCOP,
            Estado = EstadoPago.PENDIENTE,
            FechaPago = ColombiaClock.Now
        };

        await _paymentRepository.CreateAsync(pago);

        return MapToDto(pago, competencia?.Nombre);
    }

    /// <inheritdoc/>
    public Task<PaymentDto> ApproveAsync(int pagoId, int aprobadorId) =>
        _accountLock.ForPaymentAsync(pagoId, () => ApproveLockedAsync(pagoId, aprobadorId));

    private async Task<PaymentDto> ApproveLockedAsync(int pagoId, int aprobadorId)
    {
        // Se lee con la cuenta ya bloqueada: si otra petición lo aprobó mientras esta esperaba, aquí ya no está PENDIENTE
        var pago = await _paymentRepository.GetByIdAsync(pagoId)
            ?? throw new KeyNotFoundException($"Pago con Id={pagoId} no encontrado");

        if (pago.Estado != EstadoPago.PENDIENTE)
            throw new InvalidOperationException("Solo se pueden aprobar pagos en estado PENDIENTE");

        if (pago.Comprobante is null)
            throw new InvalidOperationException(
                "No se puede aprobar un pago sin comprobante adjunto. Solicite el soporte o utilice el registro manual.");

        var now = ColombiaClock.Now;
        pago.Estado = EstadoPago.APROBADO;
        pago.FechaAprobacion = now;
        pago.AprobadoPorId = aprobadorId;

        // Antes se sumaban todos los pagos aprobados de la membresía desde siempre: una vez cubierto el primer
        // mes, cualquier abono (incluso de 1.000 COP) volvía a extenderla un periodo completo
        PaymentEffect efecto = default;
        if (pago.MembresiaId.HasValue && pago.Membresia is not null)
        {
            efecto = await ApplyApprovedPaymentToMembershipAsync(pago, pago.Membresia, now);
        }

        await _paymentRepository.UpdateAsync(pago);
        if (pago.Membresia is not null)
            await RecordSurplusAsync(pago, pago.Membresia, efecto, now);

        return MapToDto(pago, saldoFavorGenerado: efecto.SaldoFavorCOP);
    }

    /// <inheritdoc/>
    public async Task<PaymentDto> RejectAsync(int pagoId, int aprobadorId, RejectPaymentDto dto)
    {
        var cleanComentario = XssSanitizer.ValidateAndSanitize(dto.ComentarioRechazo, nameof(dto.ComentarioRechazo));
        if (string.IsNullOrWhiteSpace(cleanComentario) || cleanComentario.Length < 10)
            throw new InvalidOperationException("El comentario de rechazo es obligatorio y debe tener al menos 10 caracteres (RN-05)");

        return await _accountLock.ForPaymentAsync(pagoId, () => RejectLockedAsync(pagoId, aprobadorId, cleanComentario));
    }

    private async Task<PaymentDto> RejectLockedAsync(int pagoId, int aprobadorId, string comentario)
    {
        var pago = await _paymentRepository.GetByIdAsync(pagoId)
            ?? throw new KeyNotFoundException($"Pago con Id={pagoId} no encontrado");

        if (pago.Estado != EstadoPago.PENDIENTE)
            throw new InvalidOperationException("Solo se pueden rechazar pagos en estado PENDIENTE");

        pago.Estado = EstadoPago.RECHAZADO;
        pago.ComentarioRechazo = comentario;
        pago.AprobadoPorId = aprobadorId;
        pago.FechaAprobacion = ColombiaClock.Now;

        await _paymentRepository.UpdateAsync(pago);

        return MapToDto(pago);
    }

    public async Task<IEnumerable<OverduePortfolioItemDto>> GetOverduePortfolioAsync(int? filterUserId = null)
    {
        var miembros = await _paymentRepository.GetAllMembersWithFinancialHistoryAsync();
        if (filterUserId.HasValue)
        {
            miembros = miembros.Where(m => m.Id == filterUserId.Value).ToList();
        }

        var result = new List<OverduePortfolioItemDto>();
        var now = ColombiaClock.Now;
        var saldosFavor = await _paymentRepository.GetCreditBalancesAsync(filterUserId) ?? [];

        foreach (var u in miembros)
        {
            var liquidaciones = await _paymentRepository.GetLiquidacionesByUserAsync(u.Id);
            result.Add(BuildOverdueItem(u, liquidaciones, now, saldosFavor));
        }

        return result
            .OrderByDescending(i => i.DeudaAcumuladaCOP)
            .ThenByDescending(i => i.MesesEnMora)
            .ToList();
    }

    public Task<OverduePortfolioItemDto> SetOverdueTrainingAuthorizationAsync(int usuarioId, bool autorizado) =>
        _accountLock.ForMemberAsync(usuarioId, () => SetOverdueTrainingAuthorizationLockedAsync(usuarioId, autorizado));

    private async Task<OverduePortfolioItemDto> SetOverdueTrainingAuthorizationLockedAsync(int usuarioId, bool autorizado)
    {
        var usuario = await _paymentRepository.GetUserWithFinancialHistoryAsync(usuarioId)
            ?? throw new KeyNotFoundException($"El miembro con Id={usuarioId} no existe.");

        usuario.AutorizadoEntrenarEnMora = autorizado;
        usuario.ActualizadoEn = ColombiaClock.Now;
        await _paymentRepository.UpdateUserAsync(usuario);

        var liquidaciones = await _paymentRepository.GetLiquidacionesByUserAsync(usuarioId);
        var saldosFavor = await _paymentRepository.GetCreditBalancesAsync(usuarioId) ?? [];
        return BuildOverdueItem(usuario, liquidaciones, ColombiaClock.Now, saldosFavor);
    }

    /// <summary>
    /// Cartera de un titular. Cada membresía aporta las cuotas de los periodos que ya terminaron sin pagarse, cada una por
    /// el valor de la mensualidad y sin impuestos ni recargos (<see cref="MembershipDebtRules"/>): las que todavía se
    /// pagan a tiempo y las vencidas. Antes solo se miraba la última membresía, se contaban como vencidas las
    /// liquidaciones ya pagadas, todo pago aprobado desde siempre descontaba la deuda y los periodos se medían en 30 días
    /// aunque el plan durara otra cosa.
    /// </summary>
    public static OverduePortfolioItemDto BuildOverdueItem(
        Usuario u,
        List<LiquidacionMensual> liquidaciones,
        DateTime nowColombia,
        IReadOnlyDictionary<int, decimal>? saldosFavor = null)
    {
        var membresias = u.Membresias?.ToList() ?? [];
        var pagos = u.Pagos?.ToList() ?? [];

        var detalle = membresias
            .OrderBy(m => m.Id)
            .Select(m => (Membresia: m, Deuda: MembershipDebtRules.Evaluate(
                m, membresias, pagos.Where(p => p.MembresiaId == m.Id), liquidaciones, nowColombia)))
            .ToList();

        // El próximo pago va a la membresía más antigua con cuotas vencidas o por pagar; si está al día, a la vigente
        var objetivo = detalle
            .Where(d => d.Deuda.CuotasVencidas + d.Deuda.CuotasPorPagar > 0)
            .OrderByDescending(d => d.Deuda.CuotasVencidas > 0)
            .FirstOrDefault();
        if (objetivo.Membresia is null)
        {
            objetivo = detalle
                .OrderByDescending(d => d.Deuda.AdmitePagos)
                .ThenByDescending(d => d.Membresia.Id)
                .FirstOrDefault();
        }

        var modalidad = SportifyCategoryRules.ResolveModalityFromSede(u.SedeId, u.Sede?.Nombre);
        var (numDoc, _) = SportifyCategoryRules.NormalizeOrGenerateProvisionalDocument(u.NumeroDocumento, u.Id);

        return new OverduePortfolioItemDto
        {
            UsuarioId = u.Id,
            NombreCompleto = $"{u.Nombre} {u.Apellido}".Trim(),
            TipoDocumento = string.IsNullOrWhiteSpace(u.TipoDocumento) ? "CC" : u.TipoDocumento,
            NumeroDocumento = numDoc,
            Modalidad = modalidad,
            Categoria = u.Categoria,
            MembresiaId = objetivo.Membresia?.Id,
            EstadoMembresia = objetivo.Membresia?.Estado.ToString() ?? "SIN_MEMBRESIA",
            FechaFinMembresia = objetivo.Membresia?.FechaFin,
            CuotasPorPagar = detalle.Sum(d => d.Deuda.CuotasPorPagar),
            PorPagarCOP = detalle.Sum(d => d.Deuda.PorPagarCOP),
            FechaLimitePago = objetivo.Deuda?.FechaLimitePago,
            MesesEnMora = detalle.Sum(d => d.Deuda.CuotasVencidas),
            TotalLiquidadoSinRecargosCOP = detalle.Sum(d => d.Deuda.ObligacionesVencidasCOP),
            TotalAbonadoAprobadoCOP = detalle.Sum(d => d.Deuda.AbonadoAplicadoCOP),
            DeudaAcumuladaCOP = detalle.Sum(d => d.Deuda.DeudaCOP),
            AutorizadoEntrenarEnMora = u.AutorizadoEntrenarEnMora,
            ValorCuotaCOP = objetivo.Deuda?.ValorCuotaCOP ?? 0m,
            SaldoCuotaCOP = objetivo.Deuda?.SaldoCuotaCOP ?? 0m,
            SaldoFavorCOP = saldosFavor?.GetValueOrDefault(u.Id) ?? 0m,
            TieneMovimientosSaldoFavor = saldosFavor?.ContainsKey(u.Id) ?? false,
            Membresias = detalle.Select(d => new OverdueMembershipDetailDto
            {
                MembresiaId = d.Membresia.Id,
                Plan = d.Membresia.PlanMembresia?.Nombre ?? string.Empty,
                Estado = d.Membresia.Estado.ToString(),
                FechaFin = d.Membresia.FechaFin,
                CuotasPorPagar = d.Deuda.CuotasPorPagar,
                PorPagarCOP = d.Deuda.PorPagarCOP,
                CuotasVencidas = d.Deuda.CuotasVencidas,
                DeudaCOP = d.Deuda.DeudaCOP,
                PeriodoDesde = d.Deuda.PeriodoDesde,
                PeriodoHasta = d.Deuda.PeriodoHasta,
                FechaLimitePago = d.Deuda.FechaLimitePago,
                ValorCuotaCOP = d.Deuda.ValorCuotaCOP,
                AbonadoCuotaCOP = d.Deuda.AbonadoCuotaCOP,
                AbonosPendientesCOP = d.Deuda.AbonosPendientesCOP,
                SaldoCuotaCOP = d.Deuda.SaldoCuotaCOP,
                FechaCorteMora = d.Deuda.FechaCorteMora,
                MoraCongelada = d.Deuda.MoraCongelada,
                AdmitePagos = d.Deuda.AdmitePagos
            }).ToList()
        };
    }

    public async Task DeleteAsync(int pagoId)
    {
        var pago = await _paymentRepository.GetByIdAsync(pagoId)
            ?? throw new KeyNotFoundException($"Pago con Id={pagoId} no encontrado");

        pago.EliminadoEn = ColombiaClock.Now;
        await _paymentRepository.UpdateAsync(pago);
    }

    private static PaymentDto MapToDto(Pago p) => MapToDto(p, null);

    private static PaymentDto MapToDto(Pago p, string? competenciaNombreOverride = null, decimal saldoFavorGenerado = 0m)
    {
        var nombreUsuario = p.Usuario is not null
            ? $"{p.Usuario.Nombre} {p.Usuario.Apellido}".Trim()
            : string.Empty;

        var nombreAprobador = p.AprobadoPor is not null
            ? $"{p.AprobadoPor.Nombre} {p.AprobadoPor.Apellido}".Trim()
            : null;

        return new PaymentDto
        {
            Id = p.Id,
            UsuarioId = p.UsuarioId,
            NombreUsuario = nombreUsuario,
            TipoPago = p.TipoPago.ToString(),
            MembresiaId = p.MembresiaId,
            CompetenciaId = p.CompetenciaId,
            CompetenciaNombre = p.Competencia?.Nombre ?? competenciaNombreOverride,
            DescripcionConcepto = p.DescripcionConcepto,
            MontoCOP = p.MontoCOP,
            Estado = p.Estado.ToString(),
            FechaPago = p.FechaPago,
            FechaAprobacion = p.FechaAprobacion,
            NombreAprobador = nombreAprobador,
            ComentarioRechazo = p.ComentarioRechazo,
            TieneComprobante = p.Comprobante != null,
            SaldoFavorGeneradoCOP = saldoFavorGenerado
        };
    }
}
