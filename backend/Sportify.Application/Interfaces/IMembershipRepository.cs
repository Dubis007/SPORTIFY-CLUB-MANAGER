using Sportify.Domain.Entities;

namespace Sportify.Application.Interfaces;

public interface IMembershipRepository
{
    Task<IReadOnlyList<PlanMembresia>> GetActivePlansAsync();
    Task<IReadOnlyList<Membresia>> GetAllWithDetailsAsync();
    Task<IReadOnlyList<Membresia>> GetByUserIdWithDetailsAsync(int userId);
    Task<Membresia?> GetByIdWithDetailsAsync(int id);
    Task<bool> IsActiveMemberAsync(int userId);
    Task<bool> HasActiveOrPendingMembershipAsync(int userId);
    Task<PlanMembresia?> GetPlanByIdAsync(int planId);
    Task<Membresia> AddAsync(Membresia membresia);
    Task UpdateAsync(Membresia membresia);
    /// <summary>Pagos asociados a las membresías indicadas (incluidos borrados lógicos para validar saldo a favor).</summary>
    Task<IReadOnlyList<Pago>> GetPaymentsForMembershipsAsync(IEnumerable<int> membershipIds);
    /// <summary>Liquidaciones mensuales de los titulares indicados.</summary>
    Task<IReadOnlyList<LiquidacionMensual>> GetLiquidacionesByUsersAsync(IEnumerable<int> usuarioIds);
    /// <summary>Movimientos de saldo a favor de los titulares indicados (incluidos borrados lógicos).</summary>
    Task<IReadOnlyList<MovimientoSaldoFavor>> GetCreditMovementsByUsersAsync(IEnumerable<int> usuarioIds);
    /// <summary>Borra la membresía con sus pagos y liquidaciones; devuelve las rutas de los comprobantes borrados.</summary>
    Task<IReadOnlyList<string>> HardDeleteAsync(Membresia membresia);
}
