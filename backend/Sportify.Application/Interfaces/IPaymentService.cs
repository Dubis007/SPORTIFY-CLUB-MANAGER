using Sportify.Application.DTOs.Common;
using Sportify.Application.DTOs.Payments;

namespace Sportify.Application.Interfaces;

/// <summary>Interfaz del servicio de gestión de pagos, abonos, competencias y cartera en mora.</summary>
public interface IPaymentService
{
    Task<PagedResult<PaymentDto>> GetPagedAsync(PaginationParams pagination);
    Task<PaymentSummaryDto> GetSummaryAsync();
    Task<PaymentOptionsDto> GetOptionsAsync();
    Task<PaymentDto> CreateAsync(int usuarioId, CreatePaymentDto dto);
    Task<PaymentDto> ManualRegisterAsync(int aprobadorId, ManualPaymentDto dto);
    Task<PaymentReceiptResponseDto> ManualWithReceiptAsync(ManualPaymentWithReceiptDto dto);
    Task<PaymentDto> ApproveAsync(int pagoId, int aprobadorId);
    Task<PaymentDto> RejectAsync(int pagoId, int aprobadorId, RejectPaymentDto dto);
    Task<IEnumerable<OverduePortfolioItemDto>> GetOverduePortfolioAsync(int? filterUserId = null);
    Task<OverduePortfolioItemDto> SetOverdueTrainingAuthorizationAsync(int usuarioId, bool autorizado);
}
