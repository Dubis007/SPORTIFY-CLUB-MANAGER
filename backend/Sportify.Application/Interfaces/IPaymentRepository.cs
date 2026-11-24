using Sportify.Application.DTOs.Payments;
using Sportify.Domain.Entities;

namespace Sportify.Application.Interfaces;

public interface IPaymentRepository
{
    Task<(IReadOnlyList<Pago> Items, int Total)> GetPagedAsync(int skip, int take);
    Task<PaymentSummaryDto> GetSummaryAsync();
    Task<Pago?> GetByIdAsync(int id);
    Task<Pago> CreateAsync(Pago pago);
    Task UpdateAsync(Pago pago);
    Task<Membresia?> GetMembresiaByIdAsync(int membresiaId);
    Task<Competencia?> GetCompetenciaByIdAsync(int competenciaId);
    Task<LiquidacionMensual?> GetLiquidacionMensualAsync(int usuarioId, int year, int month);
    Task<List<Pago>> GetApprovedPaymentsByUserAsync(int usuarioId);
    /// <summary>Pagos no eliminados de una membresía, en cualquier estado (para el saldo de los abonos).</summary>
    Task<List<Pago>> GetPaymentsByMembershipAsync(int membresiaId);
    Task<List<LiquidacionMensual>> GetLiquidacionesByUserAsync(int usuarioId);
    Task<bool> UserExistsAsync(int usuarioId);
    Task<Usuario?> GetUserWithFinancialHistoryAsync(int usuarioId);
    Task<List<Usuario>> GetAllMembersWithFinancialHistoryAsync();
    Task UpdateUserAsync(Usuario usuario);
    Task<IEnumerable<Usuario>> GetMembersForOptionsAsync();
    Task<IEnumerable<Membresia>> GetMembershipsForOptionsAsync();
    Task CreateComprobanteAsync(ComprobantePago comprobante);
    Task UpdateMembresiaAsync(Membresia membresia);
}
