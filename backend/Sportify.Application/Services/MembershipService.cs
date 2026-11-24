using Sportify.Application.DTOs.Audit;
using Sportify.Application.DTOs.Memberships;
using Sportify.Application.Interfaces;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Domain.Time;

namespace Sportify.Application.Services;

public class MembershipService : IMembershipService
{
    private readonly IMembershipRepository _repository;
    private readonly IAuditLogService? _auditLogService;
    private readonly IFileStorageService? _fileStorageService;

    public MembershipService(
        IMembershipRepository repository,
        IAuditLogService? auditLogService = null,
        IFileStorageService? fileStorageService = null)
    {
        _repository = repository;
        _auditLogService = auditLogService;
        _fileStorageService = fileStorageService;
    }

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
        return membresias.Select(MapToDto);
    }

    public async Task<IEnumerable<MembershipDto>> GetMembershipsByUserAsync(int userId)
    {
        var membresias = await _repository.GetByUserIdWithDetailsAsync(userId);
        return membresias.Select(MapToDto);
    }

    public async Task<MembershipDto> CreateMembershipAsync(CreateMembershipDto dto)
    {
        var userExists = await _repository.UserExistsAsync(dto.UsuarioId);
        if (!userExists)
            throw new KeyNotFoundException("Usuario no encontrado.");

        var hasActiveMembership = await _repository.HasActiveOrPendingMembershipAsync(dto.UsuarioId);
        if (hasActiveMembership)
        {
            throw new InvalidOperationException(
                "El usuario ya tiene una membresía Activa o Pendiente. No puede tener dos membresías al mismo tiempo.");
        }

        var plan = await _repository.GetPlanByIdAsync(dto.PlanMembresiaId);
        if (plan == null)
            throw new KeyNotFoundException("Plan de membresía no encontrado.");

        var membresia = new Membresia
        {
            UsuarioId = dto.UsuarioId,
            PlanMembresiaId = dto.PlanMembresiaId,
            FechaInicio = dto.FechaInicio,
            FechaFin = dto.FechaInicio.AddDays(plan.DuracionDias),
            Estado = EstadoMembresia.ACTIVA,
            CreadoEn = ColombiaClock.Now,
            ActualizadoEn = ColombiaClock.Now
        };

        var saved = await _repository.AddAsync(membresia);
        return MapToDto(saved);
    }

    public async Task<MembershipDto> UpdateMembershipStatusAsync(int id, UpdateMembershipStatusDto dto)
    {
        var membresia = await _repository.GetByIdWithDetailsAsync(id);
        if (membresia == null)
            throw new KeyNotFoundException("Membresía no encontrada.");

        // Al cancelarla se fija el día en que su mora deja de crecer; si se reactiva, la mora vuelve a correr hasta hoy
        var now = ColombiaClock.Now;
        if (dto.Estado == EstadoMembresia.SUSPENDIDA && membresia.Estado != EstadoMembresia.SUSPENDIDA)
            membresia.FechaCancelacion = now;
        else if (dto.Estado != EstadoMembresia.SUSPENDIDA)
            membresia.FechaCancelacion = null;

        membresia.Estado = dto.Estado;
        membresia.ActualizadoEn = now;

        await _repository.UpdateAsync(membresia);
        return MapToDto(membresia);
    }

    /// <inheritdoc/>
    public async Task<MembershipDto> CancelOwnMembershipAsync(int membershipId, int userId)
    {
        var membresia = await _repository.GetByIdWithDetailsAsync(membershipId);

        if (membresia == null || membresia.UsuarioId != userId)
            throw new KeyNotFoundException("Membresía no encontrada.");

        if (membresia.Estado != EstadoMembresia.ACTIVA && membresia.Estado != EstadoMembresia.PENDIENTE)
            throw new InvalidOperationException("Solo se pueden cancelar membresías activas o pendientes.");

        // La cancelación voluntaria del miembro NO elimina datos por si regresa. Lo vencido hasta hoy se sigue
        // cobrando, pero desde esta fecha la mora ya no crece; si vuelve, se le asigna una membresía nueva
        var now = ColombiaClock.Now;
        membresia.Estado = EstadoMembresia.SUSPENDIDA;
        membresia.FechaCancelacion = now;
        membresia.ActualizadoEn = now;

        await _repository.UpdateAsync(membresia);
        return MapToDto(membresia);
    }

    /// <inheritdoc/>
    public async Task<bool> HardDeleteByAdminAsync(int membershipId, int adminUserId, string adminEmail)
    {
        var membresia = await _repository.GetByIdWithDetailsAsync(membershipId);
        if (membresia is null)
            return false;

        var titularId = membresia.UsuarioId;
        var titularNombre = $"{membresia.Usuario?.Nombre} {membresia.Usuario?.Apellido}".Trim();
        var planNombre = membresia.PlanMembresia?.Nombre ?? $"Plan #{membresia.PlanMembresiaId}";

        var rutasComprobantes = await _repository.HardDeleteAsync(membresia) ?? [];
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

    private static MembershipDto MapToDto(Membresia m)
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
            CreadoEn = m.CreadoEn
        };
    }
}
