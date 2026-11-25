using Sportify.Application.DTOs.Payments;
using Sportify.Domain.Entities;

namespace Sportify.Application.Interfaces;

public interface IPaymentRepository
{
    Task<(IReadOnlyList<Pago> Items, int Total)> GetPagedAsync(PaymentFilterDto filter);
    Task<PaymentSummaryDto> GetSummaryAsync();
    Task<Pago?> GetByIdAsync(int id);
    Task<Pago> CreateAsync(Pago pago);
    Task UpdateAsync(Pago pago);
    Task<Membresia?> GetMembresiaByIdAsync(int membresiaId);
    Task<Competencia?> GetCompetenciaByIdAsync(int competenciaId);
    Task<List<Pago>> GetApprovedPaymentsByUserAsync(int usuarioId);
    /// <summary>Pagos no eliminados de una membresía, en cualquier estado (para el saldo de los abonos).</summary>
    Task<List<Pago>> GetPaymentsByMembershipAsync(int membresiaId);
    Task<List<LiquidacionMensual>> GetLiquidacionesByUserAsync(int usuarioId);
    /// <summary>Membresías del titular sin seguimiento de cambios (para saber si una fue cancelada o reemplazada).</summary>
    Task<List<Membresia>> GetMembershipsByUserAsync(int usuarioId);
    Task<bool> UserExistsAsync(int usuarioId);
    Task<Usuario?> GetUserWithFinancialHistoryAsync(int usuarioId);
    Task<List<Usuario>> GetAllMembersWithFinancialHistoryAsync();
    Task UpdateUserAsync(Usuario usuario);
    Task<IEnumerable<Usuario>> GetMembersForOptionsAsync();
    Task<IEnumerable<Membresia>> GetMembershipsForOptionsAsync();
    Task CreateComprobanteAsync(ComprobantePago comprobante);
    Task UpdateMembresiaAsync(Membresia membresia);
    /// <summary>Saldo a favor por titular (lo generado menos lo aplicado), solo de los que tienen movimientos.</summary>
    Task<Dictionary<int, decimal>> GetCreditBalancesAsync(int? usuarioId = null);
    /// <summary>Movimientos del saldo a favor del titular, del más reciente al más antiguo.</summary>
    Task<List<MovimientoSaldoFavor>> GetCreditMovementsAsync(int usuarioId);
    Task AddCreditMovementAsync(MovimientoSaldoFavor movimiento);
}
