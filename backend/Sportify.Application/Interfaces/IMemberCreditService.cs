using Sportify.Application.DTOs.Payments;

namespace Sportify.Application.Interfaces;

/// <summary>Saldo a favor de los deportistas: lo que sobra de sus pagos y cómo se aplica a sus cuotas.</summary>
public interface IMemberCreditService
{
    Task<MemberCreditDto> GetAsync(int usuarioId);

    /// <summary>Aplica el saldo a favor a la cuota más antigua sin pagar, hasta lo que falte de ella.</summary>
    Task<MemberCreditDto> ApplyAsync(int usuarioId, int registradoPorId);

    /// <summary>
    /// Revisa lo abonado a las membresías del titular cuando cambió el valor de una cuota o una membresía dejó de seguir:
    /// cubre las cuotas que ya estaban completas y pasa lo que sobra al saldo a favor. Se llama con la cuenta bloqueada.
    /// </summary>
    Task ReviewAdvancesAsync(int usuarioId, int? registradoPorId = null);
}
