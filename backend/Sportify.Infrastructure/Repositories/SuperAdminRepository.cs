using Microsoft.EntityFrameworkCore;
using Sportify.Application.DTOs.Audit;
using Sportify.Application.DTOs.Locations;
using Sportify.Application.DTOs.MembershipPlans;
using Sportify.Application.DTOs.SuperAdmin;
using Sportify.Application.Interfaces;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Domain.Time;
using Sportify.Infrastructure.Persistence;

namespace Sportify.Infrastructure.Repositories;

public sealed class SuperAdminRepository : ISuperAdminRepository
{
    private readonly SportifyDbContext _context;

    public SuperAdminRepository(SportifyDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<Club>> GetAllClubsAsync()
    {
        return await _context.Clubes
            .AsNoTracking()
            .OrderBy(c => c.Id)
            .ToListAsync();
    }

    public async Task<Club?> GetClubByIdAsync(int clubId)
    {
        return await _context.Clubes.FirstOrDefaultAsync(c => c.Id == clubId);
    }

    public async Task<bool> ClubCodeExistsAsync(string codigo, int? excludeClubId = null)
    {
        var query = _context.Clubes.AsNoTracking().Where(c => c.Codigo == codigo);
        if (excludeClubId.HasValue)
            query = query.Where(c => c.Id != excludeClubId.Value);
        return await query.AnyAsync();
    }

    public async Task<bool> EmailExistsGlobalAsync(string correo)
    {
        var normalized = correo.Trim();
        return await _context.Usuarios.IgnoreQueryFilters().AnyAsync(u => u.Correo == normalized);
    }

    public async Task<Club> ProvisionClubWithDefaultsAsync(
        Club club,
        Sede sedeEscuela,
        Sede sedeClub,
        IReadOnlyList<PlanMembresia> planesIniciales,
        Usuario adminInicial)
    {
        await using var tx = await _context.Database.BeginTransactionAsync();

        var adminRole = await _context.Roles.FirstOrDefaultAsync(r => r.Nombre == "ADMIN")
            ?? throw new InvalidOperationException("El rol ADMIN no existe en la base de datos.");

        _context.Clubes.Add(club);
        await _context.SaveChangesAsync();

        sedeEscuela.ClubId = club.Id;
        sedeClub.ClubId = club.Id;
        _context.Sedes.AddRange(sedeEscuela, sedeClub);
        await _context.SaveChangesAsync();

        foreach (var plan in planesIniciales)
        {
            plan.ClubId = club.Id;
            _context.PlanesMembresia.Add(plan);
        }

        adminInicial.ClubId = club.Id;
        adminInicial.SedeId = sedeEscuela.Id;
        adminInicial.UsuarioRoles =
        [
            new UsuarioRol
            {
                RolId = adminRole.Id,
                AsignadoEn = DateTime.UtcNow
            }
        ];
        _context.Usuarios.Add(adminInicial);

        await _context.SaveChangesAsync();
        await tx.CommitAsync();

        return club;
    }

    public async Task UpdateClubAsync(Club club)
    {
        _context.Clubes.Update(club);
        await _context.SaveChangesAsync();
    }

    public async Task<(int TotalUsuarios, int TotalAdmins)> CountClubUsersAsync(int clubId)
    {
        var totalUsuarios = await _context.Usuarios
            .IgnoreQueryFilters()
            .CountAsync(u => u.ClubId == clubId);

        var totalAdmins = await _context.Usuarios
            .IgnoreQueryFilters()
            .CountAsync(u => u.ClubId == clubId && u.UsuarioRoles.Any(ur => ur.Rol.Nombre == "ADMIN"));

        return (totalUsuarios, totalAdmins);
    }

    public async Task<Usuario?> GetClubAdminByIdAsync(int clubId, int adminId)
    {
        return await _context.Usuarios
            .IgnoreQueryFilters()
            .Include(u => u.UsuarioRoles)
                .ThenInclude(ur => ur.Rol)
            .FirstOrDefaultAsync(u =>
                u.Id == adminId &&
                u.ClubId == clubId &&
                u.UsuarioRoles.Any(ur => ur.Rol.Nombre == "ADMIN"));
    }

    public async Task<Usuario> CreateClubAdminAsync(int clubId, Usuario admin)
    {
        var adminRole = await _context.Roles.FirstOrDefaultAsync(r => r.Nombre == "ADMIN")
            ?? throw new InvalidOperationException("El rol ADMIN no existe en la base de datos.");

        var sedeEscuela = await _context.Sedes
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(s => s.ClubId == clubId && s.CodigoOficial == "ESCUELA");

        admin.ClubId = clubId;
        admin.SedeId ??= sedeEscuela?.Id;
        admin.UsuarioRoles =
        [
            new UsuarioRol
            {
                RolId = adminRole.Id,
                AsignadoEn = DateTime.UtcNow
            }
        ];

        _context.Usuarios.Add(admin);
        await _context.SaveChangesAsync();
        return admin;
    }

    public async Task UpdateUserAsync(Usuario usuario)
    {
        _context.TrackForUpdate(usuario);
        await _context.SaveChangesAsync();
    }

    public async Task<PagoLicenciaClub> AddLicensePaymentAsync(PagoLicenciaClub pago, Club clubActualizado)
    {
        await using var tx = await _context.Database.BeginTransactionAsync();
        _context.PagosLicenciaClub.Add(pago);
        _context.Clubes.Update(clubActualizado);
        await _context.SaveChangesAsync();
        await tx.CommitAsync();
        return pago;
    }

    public async Task<IReadOnlyList<PagoLicenciaClub>> GetLicensePaymentsAsync(int? clubId = null)
    {
        var query = _context.PagosLicenciaClub
            .AsNoTracking()
            .Include(p => p.Club)
            .AsQueryable();

        if (clubId.HasValue)
            query = query.Where(p => p.ClubId == clubId.Value);

        return await query
            .OrderByDescending(p => p.FechaPago)
            .ThenByDescending(p => p.Id)
            .ToListAsync();
    }

    public async Task<SuperAdminPlatformOverviewDto> BuildOverviewAsync(DateTime hoyColombia)
    {
        var clubes = await _context.Clubes
            .AsNoTracking()
            .OrderBy(c => c.Id)
            .ToListAsync();

        var usuarios = await _context.Usuarios
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(u => u.ClubId != null)
            .Select(u => new
            {
                u.Id,
                ClubId = u.ClubId!.Value,
                u.Nombre,
                u.Apellido,
                u.Correo,
                u.Activo,
                u.CreadoEn,
                EsAdmin = u.UsuarioRoles.Any(ur => ur.Rol.Nombre == "ADMIN"),
                EsMiembro = u.UsuarioRoles.Any(ur => ur.Rol.Nombre == "MIEMBRO")
            })
            .ToListAsync();

        var sedesPorClub = await _context.Sedes
            .IgnoreQueryFilters()
            .AsNoTracking()
            .GroupBy(s => s.ClubId)
            .Select(g => new { ClubId = g.Key, Total = g.Count() })
            .ToDictionaryAsync(x => x.ClubId, x => x.Total);

        var ingresosDeportivosPorClub = await _context.Pagos
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(p => p.EliminadoEn == null && p.Estado == EstadoPago.APROBADO)
            .GroupBy(p => p.ClubId)
            .Select(g => new { ClubId = g.Key, Total = g.Sum(p => p.MontoCOP) })
            .ToDictionaryAsync(x => x.ClubId, x => x.Total);

        var pagosLicencia = await _context.PagosLicenciaClub
            .AsNoTracking()
            .ToListAsync();

        var inicioMesActual = new DateTime(hoyColombia.Year, hoyColombia.Month, 1);
        var finMesActualExclusivo = inicioMesActual.AddMonths(1);

        var recaudoMesCOP = pagosLicencia
            .Where(p => p.FechaPago >= inicioMesActual && p.FechaPago < finMesActualExclusivo)
            .Sum(p => p.MontoCOP);
        var recaudoHistoricoCOP = pagosLicencia.Sum(p => p.MontoCOP);

        var pagosLicenciaPorClub = pagosLicencia
            .GroupBy(p => p.ClubId)
            .ToDictionary(g => g.Key, g => g.Sum(p => p.MontoCOP));

        var summaries = clubes.Select(c =>
        {
            var usuariosClub = usuarios.Where(u => u.ClubId == c.Id).ToList();
            var adminsClub = usuariosClub
                .Where(u => u.EsAdmin)
                .OrderBy(u => u.Id)
                .Select(u => new ClubAdminAccountDto
                {
                    Id = u.Id,
                    ClubId = c.Id,
                    NombreCompleto = $"{u.Nombre} {u.Apellido}".Trim(),
                    Correo = u.Correo,
                    Activo = u.Activo,
                    CreadoEn = u.CreadoEn
                })
                .ToList();

            var estadoComercial = c.EvaluarEstadoComercial(hoyColombia);

            return new ClubLicenseSummaryDto
            {
                Id = c.Id,
                Nombre = c.Nombre,
                Codigo = c.Codigo,
                Nit = c.Nit,
                CorreoContacto = c.CorreoContacto,
                TelefonoContacto = c.TelefonoContacto,
                Ciudad = c.Ciudad,
                PlanLicencia = c.PlanLicencia,
                ValorLicenciaCOP = c.ValorLicenciaCOP,
                EstadoLicencia = c.EstadoLicencia,
                EstadoComercial = estadoComercial,
                Activo = c.Activo,
                EstaOperativo = c.EstaOperativo,
                FechaInicioLicencia = c.FechaInicioLicencia,
                FechaVencimientoLicencia = c.FechaVencimientoLicencia,
                DiasGracia = c.DiasGracia,
                MotivoSuspension = c.MotivoSuspension,
                CreadoEn = c.CreadoEn,
                AdminsActivos = adminsClub.Count(a => a.Activo),
                TotalUsuarios = usuariosClub.Count,
                DeportistasActivos = usuariosClub.Count(u => u.EsMiembro && u.Activo),
                SedesCount = sedesPorClub.GetValueOrDefault(c.Id),
                IngresosDeportivosAprobadosCOP = ingresosDeportivosPorClub.GetValueOrDefault(c.Id),
                TotalPagadoLicenciasCOP = pagosLicenciaPorClub.GetValueOrDefault(c.Id),
                Admins = adminsClub
            };
        }).ToList();

        return new SuperAdminPlatformOverviewDto
        {
            TotalClubes = summaries.Count,
            ClubesActivos = summaries.Count(c => c.EstaOperativo),
            ClubesPorVencer = summaries.Count(c => c.EstadoComercial == "POR_VENCER"),
            ClubesEnGracia = summaries.Count(c => c.EstadoComercial is "EN_PERIODO_GRACIA" or "MORA_VENCIDA"),
            ClubesSuspendidos = summaries.Count(c => !c.EstaOperativo),
            TotalUsuariosPlataforma = usuarios.Count,
            TotalDeportistasPlataforma = usuarios.Count(u => u.EsMiembro && u.Activo),
            RecaudoLicenciasMesActualCOP = recaudoMesCOP,
            RecaudoLicenciasHistoricoCOP = recaudoHistoricoCOP,
            GeneradoEnColombia = ColombiaClock.Now,
            Clubes = summaries
        };
    }

    public async Task<ClubDetailedInspectionDto?> BuildClubInspectionAsync(int clubId, DateTime hoyColombia)
    {
        var overview = await BuildOverviewAsync(hoyColombia);
        var clubSummary = overview.Clubes.FirstOrDefault(c => c.Id == clubId);
        if (clubSummary is null)
            return null;

        var sedes = await _context.Sedes
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(s => s.ClubId == clubId)
            .OrderBy(s => s.Id)
            .Select(s => new LocationDto
            {
                Id = s.Id,
                ClubId = s.ClubId,
                CodigoOficial = s.CodigoOficial,
                Nombre = s.Nombre,
                Direccion = s.Direccion,
                Ciudad = s.Ciudad,
                Telefono = s.Telefono,
                Activo = s.Activo,
                CreadoEn = s.CreadoEn,
                UsuariosActivos = _context.Usuarios.IgnoreQueryFilters().Count(u => u.SedeId == s.Id && u.Activo && u.UsuarioRoles.Any(ur => ur.Rol.Nombre == "MIEMBRO")),
                Empleados = _context.Usuarios.IgnoreQueryFilters().Count(u => u.SedeId == s.Id && u.Activo && u.UsuarioRoles.Any(ur => ur.Rol.Nombre != "MIEMBRO" && ur.Rol.Nombre != "SUPERADMIN")),
                UsuariosVinculados = _context.Usuarios.IgnoreQueryFilters().Count(u => u.SedeId == s.Id),
                DeportistasVinculados = _context.Usuarios.IgnoreQueryFilters().Count(u => u.SedeId == s.Id && u.UsuarioRoles.Any(ur => ur.Rol.Nombre == "MIEMBRO")),
                EntrenamientosVinculados = _context.Entrenamientos.IgnoreQueryFilters().Count(e => e.SedeId == s.Id)
            })
            .ToListAsync();

        var planes = await _context.PlanesMembresia
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(p => p.ClubId == clubId)
            .OrderBy(p => p.Id)
            .Select(p => new MembershipPlanDto
            {
                Id = p.Id,
                Nombre = p.Nombre,
                Descripcion = p.Descripcion,
                PrecioCOP = p.PrecioCOP,
                DuracionDias = p.DuracionDias,
                Activo = p.Activo,
                CreadoEn = p.CreadoEn,
                MembresiasVinculadas = _context.Membresias.IgnoreQueryFilters().Count(m => m.PlanMembresiaId == p.Id)
            })
            .ToListAsync();

        var membresias = await _context.Membresias
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(m => m.ClubId == clubId)
            .Select(m => m.Estado)
            .ToListAsync();

        var pagosPendientes = await _context.Pagos
            .IgnoreQueryFilters()
            .CountAsync(p => p.ClubId == clubId && p.EliminadoEn == null && p.Estado == EstadoPago.PENDIENTE);

        var entrenamientosActivos = await _context.Entrenamientos
            .IgnoreQueryFilters()
            .CountAsync(e => e.ClubId == clubId && e.EliminadoEn == null && e.Estado != "CERRADO" && e.FechaFin >= hoyColombia);

        var competenciasActivas = await _context.Competencias
            .IgnoreQueryFilters()
            .CountAsync(c => c.ClubId == clubId && c.EliminadoEn == null && c.FechaFin >= hoyColombia);

        var pagosLicencia = await GetLicensePaymentsAsync(clubId);

        var bitacora = await _context.AuditLogs
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => a.ClubId == clubId)
            .OrderByDescending(a => a.FechaHoraColombia)
            .ThenByDescending(a => a.Id)
            .Take(15)
            .Select(a => new AuditLogDto
            {
                Id = a.Id,
                ClubId = a.ClubId,
                UsuarioId = a.UsuarioId,
                UsuarioNombre = a.UsuarioNombre,
                UsuarioCorreo = a.UsuarioCorreo,
                Rol = a.Rol,
                Accion = a.Accion,
                Entidad = a.Entidad,
                EntidadId = a.EntidadId,
                MetodoHttp = a.MetodoHttp,
                Ruta = a.Ruta,
                CodigoEstado = a.CodigoEstado,
                Detalle = a.Detalle,
                IpAddress = a.IpAddress,
                FechaHoraColombia = a.FechaHoraColombia
            })
            .ToListAsync();

        return new ClubDetailedInspectionDto
        {
            Club = clubSummary,
            Sedes = sedes,
            PlanesMembresia = planes,
            MembresiasActivas = membresias.Count(e => e == EstadoMembresia.ACTIVA),
            MembresiasPendientes = membresias.Count(e => e == EstadoMembresia.PENDIENTE),
            MembresiasSuspendidas = membresias.Count(e => e == EstadoMembresia.SUSPENDIDA),
            PagosPendientesRevision = pagosPendientes,
            EntrenamientosActivos = entrenamientosActivos,
            CompetenciasActivas = competenciasActivas,
            HistorialPagosLicencia = pagosLicencia.Select(p => new LicensePaymentDto
            {
                Id = p.Id,
                ClubId = p.ClubId,
                ClubNombre = clubSummary.Nombre,
                MontoCOP = p.MontoCOP,
                PlanLicencia = p.PlanLicencia,
                PeriodoCubierto = p.PeriodoCubierto,
                MetodoPago = p.MetodoPago,
                Referencia = p.Referencia,
                FechaPago = p.FechaPago,
                FechaVencimientoAnterior = p.FechaVencimientoAnterior,
                NuevaFechaVencimiento = p.NuevaFechaVencimiento,
                Observaciones = p.Observaciones,
                RegistradoPorId = p.RegistradoPorId,
                RegistradoPorNombre = p.RegistradoPorNombre
            }).ToList(),
            BitacoraReciente = bitacora
        };
    }
}
