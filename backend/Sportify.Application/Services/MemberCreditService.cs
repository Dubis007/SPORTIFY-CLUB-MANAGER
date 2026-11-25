using Sportify.Application.DTOs.Payments;
using Sportify.Application.Interfaces;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Domain.Rules;
using Sportify.Domain.Time;

namespace Sportify.Application.Services;

/// <summary>
/// Saldo a favor: lo que sobra cuando los abonos aprobados o la mensualidad pasan del valor de la cuota. No se pierde ni se
/// suma solo a la cuota siguiente; administración o contabilidad lo aplican a la cuota más antigua.
/// </summary>
public class MemberCreditService : IMemberCreditService
{
    private readonly IPaymentRepository _paymentRepository;
    private readonly IMemberAccountLock _accountLock;

    public MemberCreditService(IPaymentRepository paymentRepository, IMemberAccountLock? accountLock = null)
    {
        _paymentRepository = paymentRepository;
        _accountLock = accountLock ?? NoMemberAccountLock.Instance;
    }

    /// <inheritdoc/>
    public async Task<MemberCreditDto> GetAsync(int usuarioId)
    {
        var usuario = await GetMemberAsync(usuarioId);
        var saldo = await GetBalanceAsync(usuarioId);
        return await BuildDtoAsync(usuario, saldo);
    }

    /// <inheritdoc/>
    public Task<MemberCreditDto> ApplyAsync(int usuarioId, int registradoPorId) =>
        _accountLock.ForMemberAsync(usuarioId, () => ApplyLockedAsync(usuarioId, registradoPorId));

    private async Task<MemberCreditDto> ApplyLockedAsync(int usuarioId, int registradoPorId)
    {
        await ReviewAdvancesAsync(usuarioId, registradoPorId);

        var usuario = await GetMemberAsync(usuarioId);
        var saldo = await GetBalanceAsync(usuarioId);
        if (saldo <= 0)
            throw new InvalidOperationException("El deportista no tiene saldo a favor.");

        var now = ColombiaClock.Now;
        var liquidaciones = await _paymentRepository.GetLiquidacionesByUserAsync(usuarioId) ?? [];
        var cuenta = PaymentService.BuildOverdueItem(usuario, liquidaciones, now);
        var detalle = cuenta.Membresias.FirstOrDefault(m => m.MembresiaId == cuenta.MembresiaId && m.AdmitePagos);
        if (detalle is null || detalle.SaldoCuotaCOP <= 0)
            throw new InvalidOperationException("El deportista no tiene una cuota a la cual aplicar el saldo a favor.");

        var membresia = await _paymentRepository.GetMembresiaByIdAsync(detalle.MembresiaId)
            ?? throw new KeyNotFoundException($"La membresía con Id={detalle.MembresiaId} no existe.");
        var membresias = await _paymentRepository.GetMembershipsByUserAsync(usuarioId) ?? [];

        // Como un abono ya aprobado: se acumula en la cuota o la completa. Nunca pasa de lo que falta, así que no sobra
        var monto = Math.Min(saldo, detalle.SaldoCuotaCOP);
        MembershipDebtRules.ApplyApprovedPayment(membresia, TipoPago.ABONO_PARCIAL, monto, liquidaciones, membresias, now);
        membresia.ActualizadoEn = now;

        await _paymentRepository.UpdateMembresiaAsync(membresia);
        await _paymentRepository.AddCreditMovementAsync(new MovimientoSaldoFavor
        {
            UsuarioId = usuarioId,
            MembresiaId = membresia.Id,
            Tipo = TipoMovimientoSaldo.APLICADO,
            MontoCOP = monto,
            Detalle = $"Cuota del {detalle.PeriodoDesde:dd/MM/yyyy} al {detalle.PeriodoHasta:dd/MM/yyyy}",
            RegistradoPorId = registradoPorId,
            Fecha = now
        });

        return await BuildDtoAsync(await GetMemberAsync(usuarioId), saldo - monto);
    }

    /// <inheritdoc/>
    public async Task ReviewAdvancesAsync(int usuarioId, int? registradoPorId = null)
    {
        var membresias = await _paymentRepository.GetMembershipsByUserAsync(usuarioId) ?? [];
        var conAbonos = membresias.Where(m => m.AbonadoPeriodoAbiertoCOP > 0).Select(m => m.Id).ToList();
        if (conAbonos.Count == 0)
            return;

        var now = ColombiaClock.Now;
        var liquidaciones = await _paymentRepository.GetLiquidacionesByUserAsync(usuarioId) ?? [];

        foreach (var membresiaId in conAbonos)
        {
            // Con su plan y con seguimiento: la lista de arriba solo dice cuál la reemplazó
            if (await _paymentRepository.GetMembresiaByIdAsync(membresiaId) is not { } membresia)
                continue;

            var efecto = MembershipDebtRules.SettleAdvances(membresia, liquidaciones, membresias, now);
            if (!efecto.MembresiaCambio)
                continue;

            membresia.ActualizadoEn = now;
            await _paymentRepository.UpdateMembresiaAsync(membresia);
            if (efecto.SaldoFavorCOP > 0)
                await _paymentRepository.AddCreditMovementAsync(BuildSurplus(membresia, null, efecto, registradoPorId, now));
        }
    }

    /// <summary>Movimiento por lo que sobró de un pago o, sin pago, de los abonos ya aprobados.</summary>
    internal static MovimientoSaldoFavor BuildSurplus(
        Membresia membresia, Pago? pago, PaymentEffect efecto, int? registradoPorId, DateTime now)
    {
        var origen = pago is null ? "Abonos" : $"Pago #{pago.Id}";
        var detalle = efecto.CuotaCubierta is { } cuota
            ? $"{origen}: sobró de la cuota del {cuota.Desde:dd/MM/yyyy} al {cuota.Hasta:dd/MM/yyyy}"
            : $"{origen}: la membresía ya no tenía cuotas por pagar";

        return new MovimientoSaldoFavor
        {
            UsuarioId = membresia.UsuarioId,
            MembresiaId = membresia.Id,
            PagoId = pago?.Id,
            Tipo = TipoMovimientoSaldo.GENERADO,
            MontoCOP = efecto.SaldoFavorCOP,
            Detalle = detalle,
            RegistradoPorId = registradoPorId,
            Fecha = now
        };
    }

    private async Task<Usuario> GetMemberAsync(int usuarioId) =>
        await _paymentRepository.GetUserWithFinancialHistoryAsync(usuarioId)
            ?? throw new KeyNotFoundException($"El miembro con Id={usuarioId} no existe.");

    private async Task<decimal> GetBalanceAsync(int usuarioId)
    {
        var saldos = await _paymentRepository.GetCreditBalancesAsync(usuarioId);
        return saldos is not null && saldos.TryGetValue(usuarioId, out var saldo) ? saldo : 0m;
    }

    private async Task<MemberCreditDto> BuildDtoAsync(Usuario usuario, decimal saldo)
    {
        var liquidaciones = await _paymentRepository.GetLiquidacionesByUserAsync(usuario.Id) ?? [];
        var movimientos = await _paymentRepository.GetCreditMovementsAsync(usuario.Id) ?? [];
        var cuenta = PaymentService.BuildOverdueItem(usuario, liquidaciones, ColombiaClock.Now);
        var cuota = cuenta.Membresias.FirstOrDefault(m => m.MembresiaId == cuenta.MembresiaId && m.AdmitePagos);

        return new MemberCreditDto
        {
            UsuarioId = usuario.Id,
            NombreCompleto = cuenta.NombreCompleto,
            SaldoFavorCOP = saldo,
            AplicableCOP = Math.Min(Math.Max(0m, saldo), cuota?.SaldoCuotaCOP ?? 0m),
            Plan = cuota?.Plan,
            PeriodoDesde = cuota?.PeriodoDesde,
            PeriodoHasta = cuota?.PeriodoHasta,
            SaldoCuotaCOP = cuota?.SaldoCuotaCOP ?? 0m,
            Movimientos = movimientos.Select(m => new MemberCreditMovementDto
            {
                Id = m.Id,
                Tipo = m.Tipo.ToString(),
                MontoCOP = m.MontoCOP,
                Detalle = m.Detalle,
                Fecha = m.Fecha
            }).ToList()
        };
    }
}
