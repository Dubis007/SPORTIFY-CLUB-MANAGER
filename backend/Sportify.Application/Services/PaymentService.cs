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

    public PaymentService(IPaymentRepository paymentRepository, IFileStorageService fileStorageService)
    {
        _paymentRepository = paymentRepository;
        _fileStorageService = fileStorageService;
    }

    /// <inheritdoc/>
    public async Task<PagedResult<PaymentDto>> GetPagedAsync(PaginationParams pagination)
    {
        var (pagos, total) = await _paymentRepository.GetPagedAsync(pagination.Skip, pagination.PageSize);
        return new PagedResult<PaymentDto>
        {
            Items = pagos.Select(MapToDto).ToList(),
            Page = pagination.Page,
            PageSize = pagination.PageSize,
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
        if (montoCOP <= 0)
            throw new ArgumentException("El monto del pago debe ser mayor a cero.", nameof(montoCOP));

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
                    $"El monto enviado ({montoCOP:N0} COP) no coincide con el costo oficial de inscripción a la competencia ({competencia.CostoInscripcionCOP:N0} COP).");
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

        var now = ColombiaClock.Now;
        var liquidacion = await _paymentRepository.GetLiquidacionMensualAsync(usuarioId, now.Year, now.Month);
        var montoObjetivo = liquidacion?.MontoLiquidadoCOP
                         ?? membresia.PlanMembresia?.PrecioCOP
                         ?? 0m;

        if (tipoPago == TipoPago.MENSUALIDAD_TOTAL && montoObjetivo > 0)
        {
            var coincideConLiquidacion = liquidacion is not null && montoCOP == liquidacion.MontoLiquidadoCOP;
            var coincideConPlan = membresia.PlanMembresia is not null && montoCOP == membresia.PlanMembresia.PrecioCOP;

            if (!coincideConLiquidacion && !coincideConPlan)
            {
                throw new InvalidOperationException(
                    $"El monto enviado ({montoCOP:N0} COP) no coincide con el precio oficial o liquidación del plan ({montoObjetivo:N0} COP).");
            }
        }
        else if (tipoPago == TipoPago.ABONO_PARCIAL && montoObjetivo > 0)
        {
            if (montoCOP > montoObjetivo)
            {
                throw new InvalidOperationException(
                    $"El abono parcial ({montoCOP:N0} COP) no puede superar el valor total de la obligación ({montoObjetivo:N0} COP).");
            }

            // El tope es lo que falta del periodo abierto: se descuentan los abonos ya aprobados de ese periodo
            // y los que esperan revisión (antes cada abono se comparaba solo contra el total del mes)
            var pagosMembresia = await _paymentRepository.GetPaymentsByMembershipAsync(membresia.Id) ?? [];
            var liquidaciones = await _paymentRepository.GetLiquidacionesByUserAsync(membresia.UsuarioId) ?? [];
            var precioPlan = membresia.PlanMembresia?.PrecioCOP ?? 0m;

            var abonadoPeriodo = ComputeOpenPeriodCredit(
                pagosMembresia,
                fecha => ResolveMonthlyObligation(liquidaciones, precioPlan, fecha));
            var abonosPendientes = pagosMembresia
                .Where(p => p.TipoPago == TipoPago.ABONO_PARCIAL && p.Estado == EstadoPago.PENDIENTE && p.EliminadoEn == null)
                .Sum(p => p.MontoCOP);
            var saldoPendiente = montoObjetivo - abonadoPeriodo - abonosPendientes;

            if (saldoPendiente <= 0)
            {
                throw new InvalidOperationException(
                    "El periodo actual ya quedó cubierto con abonos aprobados o pendientes de aprobación.");
            }

            if (montoCOP > saldoPendiente)
            {
                throw new InvalidOperationException(
                    $"El abono parcial ({montoCOP:N0} COP) supera el saldo pendiente del periodo ({saldoPendiente:N0} COP).");
            }
        }

        return (membresia, null, cleanConcepto);
    }

    /// <summary>Obligación de un mes: la liquidación registrada para ese mes o, si no hay, el precio del plan.</summary>
    private static decimal ResolveMonthlyObligation(IEnumerable<LiquidacionMensual> liquidaciones, decimal precioPlan, DateTime fecha) =>
        liquidaciones.FirstOrDefault(l => l.Anio == fecha.Year && l.Mes == fecha.Month)?.MontoLiquidadoCOP ?? precioPlan;

    /// <summary>
    /// Lo abonado al periodo que sigue abierto. Recorre en orden los abonos aprobados de la membresía y, cada vez
    /// que el acumulado alcanza la obligación del mes en que se aprobó, lo descuenta como un periodo ya pagado.
    /// </summary>
    public static decimal ComputeOpenPeriodCredit(IEnumerable<Pago> pagosMembresia, Func<DateTime, decimal> obligacionDelMes)
    {
        var acumulado = 0m;
        foreach (var abono in pagosMembresia
                     .Where(p => p.TipoPago == TipoPago.ABONO_PARCIAL && p.Estado == EstadoPago.APROBADO && p.EliminadoEn == null)
                     .OrderBy(p => p.FechaAprobacion ?? p.FechaPago)
                     .ThenBy(p => p.Id))
        {
            acumulado += abono.MontoCOP;
            var objetivo = obligacionDelMes(abono.FechaAprobacion ?? abono.FechaPago);
            if (objetivo > 0)
                acumulado %= objetivo;
        }

        return acumulado;
    }

    /// <summary>
    /// Efecto de un pago aprobado sobre su membresía. MENSUALIDAD_TOTAL renueva un periodo; ABONO_PARCIAL renueva
    /// solo cuando lo abonado en el periodo abierto alcanza la obligación del mes; COMPETENCIA y OTRO no la tocan.
    /// Devuelve true si la membresía cambió.
    /// </summary>
    private async Task<bool> ApplyApprovedPaymentToMembershipAsync(Pago pago, Membresia membresia, DateTime now)
    {
        int periodos;
        if (pago.TipoPago == TipoPago.MENSUALIDAD_TOTAL)
        {
            periodos = 1;
        }
        else if (pago.TipoPago == TipoPago.ABONO_PARCIAL)
        {
            var precioPlan = membresia.PlanMembresia?.PrecioCOP ?? 0m;
            var pagosMembresia = await _paymentRepository.GetPaymentsByMembershipAsync(membresia.Id) ?? [];
            var liquidaciones = await _paymentRepository.GetLiquidacionesByUserAsync(membresia.UsuarioId) ?? [];
            decimal Obligacion(DateTime fecha) => ResolveMonthlyObligation(liquidaciones, precioPlan, fecha);

            var abonadoAntes = ComputeOpenPeriodCredit(pagosMembresia.Where(p => p.Id != pago.Id), Obligacion);
            var objetivo = Obligacion(now);
            periodos = objetivo > 0 ? (int)decimal.Floor((abonadoAntes + pago.MontoCOP) / objetivo) : 0;
        }
        else
        {
            return false;
        }

        if (periodos <= 0)
            return false;

        var duracionDias = membresia.PlanMembresia?.DuracionDias ?? 0;
        if (duracionDias > 0)
        {
            if (membresia.FechaFin > now)
            {
                membresia.FechaFin = membresia.FechaFin.AddDays(duracionDias * periodos);
            }
            else
            {
                membresia.FechaInicio = now;
                membresia.FechaFin = now.AddDays(duracionDias * periodos);
            }
        }

        membresia.Estado = EstadoMembresia.ACTIVA;
        return true;
    }

    /// <summary>En los pagos manuales el titular lo elige el contador: un id inexistente terminaba en un 500.</summary>
    private async Task EnsureTitularExistsAsync(int usuarioId)
    {
        if (usuarioId <= 0 || !await _paymentRepository.UserExistsAsync(usuarioId))
            throw new KeyNotFoundException($"El usuario con Id={usuarioId} no existe.");
    }

    public async Task<PaymentDto> ManualRegisterAsync(int aprobadorId, ManualPaymentDto dto)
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
        if (membresia is not null && await ApplyApprovedPaymentToMembershipAsync(pago, membresia, now))
        {
            await _paymentRepository.UpdateMembresiaAsync(membresia);
        }

        return MapToDto(pago, competencia?.Nombre);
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
    public async Task<PaymentDto> ApproveAsync(int pagoId, int aprobadorId)
    {
        var pago = await _paymentRepository.GetByIdAsync(pagoId)
            ?? throw new KeyNotFoundException($"Pago con Id={pagoId} no encontrado");

        if (pago.Estado != EstadoPago.PENDIENTE)
            throw new InvalidOperationException("Solo se pueden aprobar pagos en estado PENDIENTE");

        var now = ColombiaClock.Now;
        pago.Estado = EstadoPago.APROBADO;
        pago.FechaAprobacion = now;
        pago.AprobadoPorId = aprobadorId;

        // Antes se sumaban todos los pagos aprobados de la membresía desde siempre: una vez cubierto el primer
        // mes, cualquier abono (incluso de 1.000 COP) volvía a extenderla un periodo completo
        if (pago.MembresiaId.HasValue && pago.Membresia is not null)
        {
            await ApplyApprovedPaymentToMembershipAsync(pago, pago.Membresia, now);
        }

        await _paymentRepository.UpdateAsync(pago);

        return MapToDto(pago);
    }

    /// <inheritdoc/>
    public async Task<PaymentDto> RejectAsync(int pagoId, int aprobadorId, RejectPaymentDto dto)
    {
        var cleanComentario = XssSanitizer.ValidateAndSanitize(dto.ComentarioRechazo, nameof(dto.ComentarioRechazo));
        if (string.IsNullOrWhiteSpace(cleanComentario) || cleanComentario.Length < 10)
            throw new InvalidOperationException("El comentario de rechazo es obligatorio y debe tener al menos 10 caracteres (RN-05)");

        var pago = await _paymentRepository.GetByIdAsync(pagoId)
            ?? throw new KeyNotFoundException($"Pago con Id={pagoId} no encontrado");

        if (pago.Estado != EstadoPago.PENDIENTE)
            throw new InvalidOperationException("Solo se pueden rechazar pagos en estado PENDIENTE");

        pago.Estado = EstadoPago.RECHAZADO;
        pago.ComentarioRechazo = cleanComentario;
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

        foreach (var u in miembros)
        {
            var liquidaciones = await _paymentRepository.GetLiquidacionesByUserAsync(u.Id);
            result.Add(BuildOverdueItem(u, liquidaciones, now));
        }

        return result
            .OrderByDescending(i => i.DeudaAcumuladaCOP)
            .ThenByDescending(i => i.MesesEnMora)
            .ToList();
    }

    public async Task<OverduePortfolioItemDto> SetOverdueTrainingAuthorizationAsync(int usuarioId, bool autorizado)
    {
        var usuario = await _paymentRepository.GetUserWithFinancialHistoryAsync(usuarioId)
            ?? throw new KeyNotFoundException($"El miembro con Id={usuarioId} no existe.");

        usuario.AutorizadoEntrenarEnMora = autorizado;
        usuario.ActualizadoEn = ColombiaClock.Now;
        await _paymentRepository.UpdateUserAsync(usuario);

        var liquidaciones = await _paymentRepository.GetLiquidacionesByUserAsync(usuarioId);
        return BuildOverdueItem(usuario, liquidaciones, ColombiaClock.Now);
    }

    public static OverduePortfolioItemDto BuildOverdueItem(
        Usuario u,
        List<LiquidacionMensual> liquidaciones,
        DateTime nowColombia)
    {
        var membresia = u.Membresias?
            .OrderByDescending(m => m.FechaFin)
            .FirstOrDefault();

        var precioPlan = membresia?.PlanMembresia?.PrecioCOP ?? 50_000m;
        var mesesEnMora = 0;

        if (membresia is not null)
        {
            if (membresia.FechaFin < nowColombia.Date || membresia.Estado == EstadoMembresia.VENCIDA)
            {
                var diffDays = Math.Max(1, (int)(nowColombia.Date - membresia.FechaFin.Date).TotalDays);
                mesesEnMora = Math.Max(1, (int)Math.Ceiling(diffDays / 30.0));
            }
            else if (ColombiaClock.IsPastMonthlyPaymentCutoff(nowColombia) && membresia.Estado == EstadoMembresia.PENDIENTE)
            {
                mesesEnMora = 1;
            }
        }

        // Cálculo de deuda acumulada SIN impuestos ni recargos:
        // Si existen liquidaciones mensuales registradas se suman; de lo contrario se multiplica mesesEnMora * precioPlan
        decimal totalObligacionSinRecargos;
        if (liquidaciones.Count > 0)
        {
            mesesEnMora = Math.Max(mesesEnMora, liquidaciones.Count);
            totalObligacionSinRecargos = liquidaciones.Sum(l => l.MontoLiquidadoCOP);
        }
        else
        {
            totalObligacionSinRecargos = mesesEnMora * precioPlan;
        }

        var pagosAprobadosMembresia = u.Pagos?
            .Where(p => p.Estado == EstadoPago.APROBADO
                && p.EliminadoEn == null
                && p.TipoPago is TipoPago.MENSUALIDAD_TOTAL or TipoPago.ABONO_PARCIAL)
            .ToList() ?? new List<Pago>();

        // Para cálculo de saldo sobre periodos en mora / liquidaciones activas
        var totalAbonado = liquidaciones.Count > 0
            ? pagosAprobadosMembresia.Sum(p => p.MontoCOP)
            : pagosAprobadosMembresia
                .Where(p => membresia == null || p.FechaPago >= membresia.FechaFin)
                .Sum(p => p.MontoCOP);

        var deudaAcumulada = Math.Max(0m, totalObligacionSinRecargos - totalAbonado);
        if (deudaAcumulada == 0m && liquidaciones.Count > 0)
        {
            mesesEnMora = 0;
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
            MembresiaId = membresia?.Id,
            EstadoMembresia = membresia?.Estado.ToString() ?? "SIN_MEMBRESIA",
            FechaFinMembresia = membresia?.FechaFin,
            MesesEnMora = mesesEnMora,
            TotalLiquidadoSinRecargosCOP = totalObligacionSinRecargos,
            TotalAbonadoAprobadoCOP = totalAbonado,
            DeudaAcumuladaCOP = deudaAcumulada,
            AutorizadoEntrenarEnMora = u.AutorizadoEntrenarEnMora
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

    private static PaymentDto MapToDto(Pago p, string? competenciaNombreOverride)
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
            TieneComprobante = p.Comprobante != null
        };
    }
}
