using Sportify.Application.DTOs.Audit;
using Sportify.Application.DTOs.Memberships;
using Sportify.Application.Interfaces;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Domain.Rules;
using Sportify.Domain.Time;

namespace Sportify.Application.Services;

public class MembershipService : IMembershipService
{
    private readonly IMembershipRepository _repository;
    private readonly IAuditLogService? _auditLogService;
    private readonly IFileStorageService? _fileStorageService;
    private readonly IMemberAccountLock _accountLock;
    private readonly IMemberCreditService? _creditService;

    public MembershipService(
        IMembershipRepository repository,
        IAuditLogService? auditLogService = null,
        IFileStorageService? fileStorageService = null,
        IMemberAccountLock? accountLock = null,
        IMemberCreditService? creditService = null)
    {
        _repository = repository;
        _auditLogService = auditLogService;
        _fileStorageService = fileStorageService;
        _accountLock = accountLock ?? NoMemberAccountLock.Instance;
        _creditService = creditService;
    }

    /// <summary>Lo abonado a una membresía que dejó de seguir y ya no debe cuotas queda como saldo a favor.</summary>
    private Task ReleaseAdvancesAsync(int usuarioId) =>
        _creditService?.ReviewAdvancesAsync(usuarioId) ?? Task.CompletedTask;

    public async Task<IEnumerable<PlanMembresiaDto>> GetPlansAsync()
    {
        var planes = await _repository.GetActivePlansAsync();

        return planes.Select(p => new PlanMembresiaDto
        {
            Id = p.Id,
            Nombre = p.Nombre,
            Descripcion = p.Descripcion,
            PrecioCOP = p.PrecioCOP,
            DuracionDias = p.DuracionDias,
            Activo = p.Activo
        });
    }

    public async Task<IEnumerable<MembershipDto>> GetAllMembershipsAsync()
    {
        var membresias = await _repository.GetAllWithDetailsAsync();
        return await MapListWithDeleteChecksAsync(membresias);
    }

    public async Task<IEnumerable<MembershipDto>> GetMembershipsByUserAsync(int userId)
    {
        var membresias = await _repository.GetByUserIdWithDetailsAsync(userId);
        return await MapListWithDeleteChecksAsync(membresias);
    }

    public async Task<MembershipDeleteCheckDto?> GetDeleteCheckAsync(int membershipId)
    {
        var membresia = await _repository.GetByIdWithDetailsAsync(membershipId);
        if (membresia is null)
            return null;

        return await EvaluateDeleteCheckForSingleAsync(membresia);
    }

    /// <summary>Con la cuenta bloqueada: dos altas simultáneas no pueden dejar dos membresías vigentes.</summary>
    public Task<MembershipDto> CreateMembershipAsync(CreateMembershipDto dto) =>
        _accountLock.ForMemberAsync(dto.UsuarioId, () => CreateMembershipLockedAsync(dto));

    private async Task<MembershipDto> CreateMembershipLockedAsync(CreateMembershipDto dto)
    {
        // Un año mal escrito (1990 en vez de 2026) dejaba cobradas cientos de cuotas vencidas
        ClubDateRules.EnsureInRange(dto.FechaInicio, "La fecha de inicio");

        if (!await _repository.IsActiveMemberAsync(dto.UsuarioId))
            throw new InvalidOperationException("Solo se asignan membresías a deportistas activos.");

        var hasActiveMembership = await _repository.HasActiveOrPendingMembershipAsync(dto.UsuarioId);
        if (hasActiveMembership)
        {
            throw new InvalidOperationException(
                "El usuario ya tiene una membresía Activa o Pendiente. No puede tener dos membresías al mismo tiempo.");
        }

        var plan = await _repository.GetPlanByIdAsync(dto.PlanMembresiaId);
        if (plan == null)
            throw new KeyNotFoundException("Plan de membresía no encontrado.");

        if (!plan.Activo)
            throw new InvalidOperationException($"El plan '{plan.Nombre}' está desactivado. Elige uno habilitado para nuevas suscripciones.");

        // Fecha sin zona: con la marca UTC del ISO, la respuesta se mostraba como el día anterior en Colombia
        var inicio = DateTime.SpecifyKind(dto.FechaInicio.Date, DateTimeKind.Unspecified);
        var membresia = new Membresia
        {
            UsuarioId = dto.UsuarioId,
            PlanMembresiaId = dto.PlanMembresiaId,
            PrecioPactadoCOP = plan.PrecioCOP,
            DuracionDiasPactada = plan.DuracionDias,
            FechaInicio = inicio,
            FechaFin = inicio.AddDays(plan.DuracionDias), // Fin del primer periodo, que se paga cuando termina
            Estado = EstadoMembresia.ACTIVA,
            CreadoEn = ColombiaClock.Now,
            ActualizadoEn = ColombiaClock.Now
        };

        var saved = await _repository.AddAsync(membresia);
        await ReleaseAdvancesAsync(dto.UsuarioId); // La nueva reemplaza a las anteriores
        return MapToDto(saved);
    }

    public Task<MembershipDto> UpdateMembershipStatusAsync(int id, UpdateMembershipStatusDto dto) =>
        _accountLock.ForMembershipAsync(id, () => UpdateMembershipStatusLockedAsync(id, dto));

    private async Task<MembershipDto> UpdateMembershipStatusLockedAsync(int id, UpdateMembershipStatusDto dto)
    {
        var membresia = await _repository.GetByIdWithDetailsAsync(id);
        if (membresia == null)
            throw new KeyNotFoundException("Membresía no encontrada.");

        if (!Enum.IsDefined(dto.Estado))
            throw new ArgumentException("El estado de la membresía no es válido.");

        if (membresia.Estado == EstadoMembresia.SUSPENDIDA)
        {
            if (dto.Estado == EstadoMembresia.SUSPENDIDA)
                return MapToDto(membresia);

            // Lo que debe quedó fijo el día en que se canceló. Reactivarla volvería a correr la mora de los meses en
            // que el deportista no estuvo, así que quien regresa recibe una membresía nueva
            throw new InvalidOperationException(
                "La membresía está cancelada y no se puede reactivar. Si el deportista regresa, se le asigna una membresía nueva.");
        }

        var now = ColombiaClock.Now;
        if (dto.Estado == EstadoMembresia.SUSPENDIDA)
            membresia.FechaCancelacion = now;

        membresia.Estado = dto.Estado;
        membresia.ActualizadoEn = now;

        await _repository.UpdateAsync(membresia);
        await ReleaseAdvancesAsync(membresia.UsuarioId);
        return MapToDto(membresia);
    }

    /// <inheritdoc/>
    public Task<MembershipDto> CancelOwnMembershipAsync(int membershipId, int userId) =>
        _accountLock.ForMembershipAsync(membershipId, () => CancelOwnMembershipLockedAsync(membershipId, userId));

    private async Task<MembershipDto> CancelOwnMembershipLockedAsync(int membershipId, int userId)
    {
        var membresia = await _repository.GetByIdWithDetailsAsync(membershipId);

        if (membresia == null || membresia.UsuarioId != userId)
            throw new KeyNotFoundException("Membresía no encontrada.");

        if (membresia.Estado != EstadoMembresia.ACTIVA && membresia.Estado != EstadoMembresia.PENDIENTE)
            throw new InvalidOperationException("Solo se pueden cancelar membresías activas o pendientes.");

        // La cancelación voluntaria del miembro NO elimina datos por si regresa. Los periodos que ya terminaron se siguen
        // cobrando, pero desde esta fecha la deuda ya no crece; si vuelve, se le asigna una membresía nueva
        var now = ColombiaClock.Now;
        membresia.Estado = EstadoMembresia.SUSPENDIDA;
        membresia.FechaCancelacion = now;
        membresia.ActualizadoEn = now;

        await _repository.UpdateAsync(membresia);
        await ReleaseAdvancesAsync(membresia.UsuarioId);
        return MapToDto(membresia);
    }

    /// <inheritdoc/>
    public async Task<bool> HardDeleteByAdminAsync(int membershipId, int adminUserId, string adminEmail)
    {
        var borrada = await _accountLock.ForMembershipAsync(membershipId, () => HardDeleteLockedAsync(membershipId));
        if (borrada is null)
            return false;

        // Los archivos se borran cuando la base ya confirmó: si el borrado se deshace, los comprobantes siguen ahí
        var (titularId, titularNombre, planNombre, rutasComprobantes) = borrada;
        var (archivosBorrados, archivosFallidos) = StoredFileCleanup.DeleteStoredFiles(_fileStorageService, rutasComprobantes);
        var detalleArchivos = archivosFallidos > 0
            ? $" Comprobantes borrados del disco: {archivosBorrados}; no se pudieron borrar: {archivosFallidos}."
            : $" Comprobantes borrados del disco: {archivosBorrados}.";

        if (_auditLogService is not null)
        {
            await _auditLogService.RecordAsync(new CreateAuditLogDto
            {
                UsuarioId = adminUserId,
                UsuarioNombre = adminEmail,
                UsuarioCorreo = adminEmail,
                Rol = "ADMIN",
                Accion = "HARD_DELETE",
                Entidad = "Membresia",
                EntidadId = membershipId.ToString(),
                MetodoHttp = "DELETE",
                Ruta = $"/api/memberships/{membershipId}",
                CodigoEstado = 204,
                Detalle = $"Eliminación física definitiva de membresía #{membershipId} ({planNombre}) del usuario #{titularId} ({titularNombre}) por ADMIN.{detalleArchivos}"
            });
        }

        return true;
    }

    private sealed record DeletedMembership(
        int TitularId, string TitularNombre, string PlanNombre, IReadOnlyList<string> RutasComprobantes);

    private async Task<DeletedMembership?> HardDeleteLockedAsync(int membershipId)
    {
        var membresia = await _repository.GetByIdWithDetailsAsync(membershipId);
        if (membresia is null)
            return null;

        var check = await EvaluateDeleteCheckForSingleAsync(membresia);
        if (!check.PuedeEliminarse)
            throw new InvalidOperationException(check.Motivo ?? "No se puede eliminar la membresía porque tiene obligaciones pendientes.");

        var titularNombre = $"{membresia.Usuario?.Nombre} {membresia.Usuario?.Apellido}".Trim();
        var planNombre = membresia.PlanMembresia?.Nombre ?? $"Plan #{membresia.PlanMembresiaId}";
        var rutas = await _repository.HardDeleteAsync(membresia) ?? [];

        return new DeletedMembership(membresia.UsuarioId, titularNombre, planNombre, rutas);
    }

    private async Task<List<MembershipDto>> MapListWithDeleteChecksAsync(IReadOnlyList<Membresia> membresias)
    {
        if (membresias.Count == 0)
            return [];

        var membershipIds = membresias.Select(m => m.Id).ToList();
        var userIds = membresias.Select(m => m.UsuarioId).Distinct().ToList();
        var pagos = await _repository.GetPaymentsForMembershipsAsync(membershipIds) ?? [];
        var liquidaciones = await _repository.GetLiquidacionesByUsersAsync(userIds) ?? [];
        var movimientos = await _repository.GetCreditMovementsByUsersAsync(userIds) ?? [];
        var now = ColombiaClock.Now;

        var membresiasPorUsuario = membresias.ToLookup(m => m.UsuarioId);
        var pagosPorMembresia = pagos.Where(p => p.MembresiaId.HasValue).ToLookup(p => p.MembresiaId!.Value);
        var liquidacionesPorUsuario = liquidaciones.ToLookup(l => l.UsuarioId);
        var movimientosPorUsuario = movimientos.ToLookup(s => s.UsuarioId);

        return membresias.Select(m =>
        {
            var check = EvaluateDeleteCheck(
                m,
                membresiasPorUsuario[m.UsuarioId].ToList(),
                pagosPorMembresia[m.Id].ToList(),
                liquidacionesPorUsuario[m.UsuarioId].ToList(),
                movimientosPorUsuario[m.UsuarioId].ToList(),
                now);

            return MapToDto(m, check);
        }).ToList();
    }

    private async Task<MembershipDeleteCheckDto> EvaluateDeleteCheckForSingleAsync(Membresia membresia)
    {
        var membresiasUsuario = (await _repository.GetByUserIdWithDetailsAsync(membresia.UsuarioId) ?? []).ToList();
        if (membresiasUsuario.All(m => m.Id != membresia.Id))
            membresiasUsuario.Add(membresia);

        var pagos = await _repository.GetPaymentsForMembershipsAsync([membresia.Id]) ?? [];
        var liquidaciones = await _repository.GetLiquidacionesByUsersAsync([membresia.UsuarioId]) ?? [];
        var movimientos = await _repository.GetCreditMovementsByUsersAsync([membresia.UsuarioId]) ?? [];

        return EvaluateDeleteCheck(
            membresia,
            membresiasUsuario,
            pagos,
            liquidaciones,
            movimientos,
            ColombiaClock.Now);
    }

    internal static MembershipDeleteCheckDto EvaluateDeleteCheck(
        Membresia membresia,
        IReadOnlyList<Membresia> membresiasUsuario,
        IReadOnlyList<Pago> pagosDeLaMembresia,
        IReadOnlyList<LiquidacionMensual> liquidacionesUsuario,
        IReadOnlyList<MovimientoSaldoFavor> movimientosUsuario,
        DateTime nowColombia)
    {
        var pagosActivos = pagosDeLaMembresia.Where(p => p.EliminadoEn is null).ToList();
        var deuda = MembershipDebtRules.Evaluate(
            membresia,
            membresiasUsuario,
            pagosActivos,
            liquidacionesUsuario,
            nowColombia);

        var pagosEnRevision = pagosActivos.Count(p => p.Estado == EstadoPago.PENDIENTE);
        var todosLosPagoIds = pagosDeLaMembresia.Select(p => p.Id).ToHashSet();
        var movimientosPropios = movimientosUsuario
            .Where(s => s.MembresiaId == membresia.Id || (s.PagoId is int pagoId && todosLosPagoIds.Contains(pagoId)))
            .ToList();
        var saldoFavorComprometido = movimientosUsuario.Except(movimientosPropios).Sum(s => s.MontoConSigno) < 0;

        var montoPendiente = deuda.DeudaCOP + deuda.PorPagarCOP;
        var puedeEliminarse =
            deuda.CuotasVencidas == 0 &&
            deuda.CuotasPorPagar == 0 &&
            montoPendiente == 0m &&
            pagosEnRevision == 0 &&
            !saldoFavorComprometido;

        string? motivo = null;
        if (!puedeEliminarse)
        {
            var razones = new List<string>();
            if (montoPendiente > 0m || deuda.CuotasVencidas > 0 || deuda.CuotasPorPagar > 0)
            {
                var detalleCuotas = new List<string>();
                if (deuda.CuotasVencidas > 0) detalleCuotas.Add($"{deuda.CuotasVencidas} cuota(s) vencida(s)");
                if (deuda.CuotasPorPagar > 0) detalleCuotas.Add($"{deuda.CuotasPorPagar} cuota(s) por pagar");
                var desglose = detalleCuotas.Count > 0 ? $" ({string.Join(" y ", detalleCuotas)})" : string.Empty;
                razones.Add($"tiene un saldo pendiente de {ColombianPesos.Format(montoPendiente)} COP{desglose}");
            }

            if (pagosEnRevision > 0)
            {
                razones.Add($"tiene {pagosEnRevision} pago(s) pendiente(s) de revisión");
            }

            if (saldoFavorComprometido)
            {
                razones.Add("el saldo a favor que generó ya se aplicó a una cuota de otra membresía");
            }

            motivo = $"No se puede eliminar la membresía porque {string.Join("; además ", razones)}. " +
                     "Use «Desactivar» para cancelarla, congelar la deuda y conservar el historial.";
        }

        return new MembershipDeleteCheckDto
        {
            MembresiaId = membresia.Id,
            PuedeEliminarse = puedeEliminarse,
            MontoPendienteCOP = montoPendiente,
            DeudaVencidaCOP = deuda.DeudaCOP,
            PorPagarCOP = deuda.PorPagarCOP,
            CuotasVencidas = deuda.CuotasVencidas,
            CuotasPorPagar = deuda.CuotasPorPagar,
            PagosEnRevision = pagosEnRevision,
            SaldoFavorComprometido = saldoFavorComprometido,
            Motivo = motivo
        };
    }

    private static MembershipDto MapToDto(Membresia m, MembershipDeleteCheckDto? deleteCheck = null)
    {
        return new MembershipDto
        {
            Id = m.Id,
            UsuarioId = m.UsuarioId,
            UsuarioNombre = $"{m.Usuario?.Nombre} {m.Usuario?.Apellido}".Trim(),
            PlanMembresiaId = m.PlanMembresiaId,
            PlanNombre = m.PlanMembresia?.Nombre ?? string.Empty,
            FechaInicio = m.FechaInicio,
            FechaFin = m.FechaFin,
            Estado = m.Estado.ToString(),
            CreadoEn = m.CreadoEn,
            PuedeEliminarse = deleteCheck?.PuedeEliminarse ?? true,
            MontoPendienteCOP = deleteCheck?.MontoPendienteCOP ?? 0m,
            PagosEnRevision = deleteCheck?.PagosEnRevision ?? 0,
            MotivoNoEliminable = deleteCheck?.Motivo
        };
    }
}
