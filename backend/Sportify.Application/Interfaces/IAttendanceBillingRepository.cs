using Sportify.Domain.Entities;

namespace Sportify.Application.Interfaces;

public interface IAttendanceBillingRepository
{
    Task<List<Usuario>> GetActiveMembersWithMembershipsAsync();
    Task<List<Asistencia>> GetAttendancesByMonthAsync(int year, int month);
    Task<List<LiquidacionMensual>> GetLiquidacionesByMonthAsync(int year, int month);
    Task<LiquidacionMensual?> GetLiquidacionAsync(int usuarioId, int year, int month);
    Task<LiquidacionMensual> UpsertLiquidacionAsync(LiquidacionMensual liquidacion);
}
