using Sportify.Application.DTOs.MembershipPlans;
using Sportify.Application.Interfaces;
using Sportify.Domain.Entities;

namespace Sportify.Application.Services;

public class MembershipPlanService : IMembershipPlanService
{
    private readonly IMembershipPlanRepository _repository;
    private readonly IMemberAccountLock _accountLock;

    public MembershipPlanService(IMembershipPlanRepository repository, IMemberAccountLock? accountLock = null)
    {
        _repository = repository;
        _accountLock = accountLock ?? NoMemberAccountLock.Instance;
    }

    public async Task<IEnumerable<MembershipPlanDto>> GetAllAsync()
    {
        var plans = await _repository.GetAllAsync();
        return plans.Where(p => p.Activo).Select(p => MapToDto(p));
    }

    public async Task<IEnumerable<MembershipPlanDto>> GetAllWithUsageAsync()
    {
        var plans = await _repository.GetAllAsync();
        var usage = await _repository.CountMembershipsByPlanAsync();
        return plans.Select(p => MapToDto(p, usage.GetValueOrDefault(p.Id)));
    }

    public async Task<MembershipPlanDto> CreateAsync(SaveMembershipPlanDto dto)
    {
        var plan = new PlanMembresia
        {
            Nombre = dto.Nombre,
            Descripcion = dto.Descripcion,
            PrecioCOP = dto.PrecioCOP,
            DuracionDias = dto.DuracionDias,
            Activo = dto.Activo,
            CreadoEn = DateTime.UtcNow
        };

        var saved = await _repository.AddAsync(plan);
        return MapToDto(saved);
    }

    public Task<MembershipPlanDto?> UpdateAsync(int id, SaveMembershipPlanDto dto) =>
        _accountLock.ForPlanCatalogAsync(() => UpdateLockedAsync(id, dto));

    private async Task<MembershipPlanDto?> UpdateLockedAsync(int id, SaveMembershipPlanDto dto)
    {
        var plan = await _repository.GetByIdAsync(id);
        if (plan == null) return null;

        if (plan.Activo && !dto.Activo)
            await EnsureAnotherActivePlanAsync(plan, "desactivar");

        // Congelar condiciones previas en membresías heredadas sin snapshot antes de actualizar el plan
        if (plan.PrecioCOP != dto.PrecioCOP || plan.DuracionDias != dto.DuracionDias)
            await _repository.SnapshotLegacyMembershipsAsync(plan.Id, plan.PrecioCOP, plan.DuracionDias);

        plan.Nombre = dto.Nombre;
        plan.Descripcion = dto.Descripcion;
        plan.PrecioCOP = dto.PrecioCOP;
        plan.DuracionDias = dto.DuracionDias;
        plan.Activo = dto.Activo;

        await _repository.UpdateAsync(plan);
        return MapToDto(plan);
    }

    public Task<bool> SetStatusAsync(int id, bool activo) =>
        _accountLock.ForPlanCatalogAsync(() => SetStatusLockedAsync(id, activo));

    private async Task<bool> SetStatusLockedAsync(int id, bool activo)
    {
        var plan = await _repository.GetByIdAsync(id);
        if (plan == null) return false;

        if (plan.Activo && !activo)
            await EnsureAnotherActivePlanAsync(plan, "desactivar");
        plan.Activo = activo;

        await _repository.UpdateAsync(plan);
        return true;
    }

    public Task<bool> DeleteAsync(int id) =>
        _accountLock.ForPlanCatalogAsync(() => DeleteLockedAsync(id));

    private async Task<bool> DeleteLockedAsync(int id)
    {
        var plan = await _repository.GetByIdAsync(id);
        if (plan == null) return false;

        // La clave foránea de las membresías no borra en cascada: sin este aviso la base rechazaría el borrado
        var membresias = await _repository.CountMembershipsAsync(id);
        if (membresias > 0)
        {
            throw new InvalidOperationException(
                $"No se puede eliminar el plan '{plan.Nombre}' porque {membresias} membresía(s) lo usan en su historial. " +
                "Desactívelo para que no se ofrezca en nuevas suscripciones y conservar el historial.");
        }

        await EnsureAnotherActivePlanAsync(plan, "eliminar");

        await _repository.DeleteAsync(plan);
        return true;
    }

    /// <summary>
    /// Sin un plan activo no se pueden asignar membresías nuevas, así que el club siempre conserva al menos uno.
    /// </summary>
    private async Task EnsureAnotherActivePlanAsync(PlanMembresia plan, string accion)
    {
        if (!await _repository.HasOtherActivePlanAsync(plan.Id))
        {
            throw new InvalidOperationException(
                $"No se puede {accion} el plan '{plan.Nombre}' porque no queda otro plan activo, y el club necesita al menos uno " +
                "para asignar membresías. Active o cree otro plan primero.");
        }
    }

    private static MembershipPlanDto MapToDto(PlanMembresia p, int? membresiasVinculadas = null) => new()
    {
        Id = p.Id,
        Nombre = p.Nombre,
        Descripcion = p.Descripcion,
        PrecioCOP = p.PrecioCOP,
        DuracionDias = p.DuracionDias,
        Activo = p.Activo,
        CreadoEn = p.CreadoEn,
        MembresiasVinculadas = membresiasVinculadas
    };
}
