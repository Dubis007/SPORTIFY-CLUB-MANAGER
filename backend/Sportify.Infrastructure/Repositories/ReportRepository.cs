using Microsoft.EntityFrameworkCore;
using Sportify.Application.DTOs.Reports;
using Sportify.Application.Interfaces;
using Sportify.Domain.Entities;
using Sportify.Domain.Rules;
using Sportify.Domain.Time;
using Sportify.Infrastructure.Persistence;

namespace Sportify.Infrastructure.Repositories;

public class ReportRepository : IReportRepository
{
    private readonly SportifyDbContext _context;

    public ReportRepository(SportifyDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<PaymentReportRowDto>> GetPaymentsReportDataAsync()
    {
        var pagos = await _context.Pagos
            .Include(p => p.Usuario)
            .OrderByDescending(p => p.FechaPago)
            .ToListAsync();

        return pagos.Select(p => new PaymentReportRowDto
        {
            Id = p.Id,
            UsuarioNombre = $"{p.Usuario?.Nombre} {p.Usuario?.Apellido}".Trim(),
            MontoCOP = p.MontoCOP,
            Estado = p.Estado.ToString(),
            FechaPago = p.FechaPago,
            FechaAprobacion = p.FechaAprobacion
        }).ToList();
    }

    public async Task<IReadOnlyList<MemberReportRowDto>> GetActiveMembersReportDataAsync()
    {
        var usuarios = await ActiveMembers(_context)
            .Include(u => u.Sede)
            .OrderBy(u => u.Apellido)
            .ToListAsync();

        return usuarios.Select(u => new MemberReportRowDto
        {
            NombreCompleto = $"{u.Nombre} {u.Apellido}".Trim(),
            Correo = u.Correo,
            Categoria = $"{SportifyCategoryRules.ResolveModalityFromSede(u.SedeId, u.Sede?.Nombre, u.Sede?.CodigoOficial)} · {SportifyCategoryRules.ResolveMemberCategory(u)}",
            FechaRegistro = u.CreadoEn
        }).ToList();
    }

    /// <summary>Sin el personal: el contador también descarga el reporte y su lista de usuarios no le muestra esos correos.</summary>
    public static IQueryable<Usuario> ActiveMembers(SportifyDbContext context) =>
        context.Usuarios.Where(u => u.Activo && u.UsuarioRoles.Any(ur => ur.Rol.Nombre == "MIEMBRO"));

    public async Task<IReadOnlyList<LocationReportRowDto>> GetLocationsReportDataAsync()
    {
        var sedes = await _context.Sedes
            .OrderBy(s => s.Nombre)
            .ToListAsync();

        return sedes.Select(s => new LocationReportRowDto
        {
            Nombre = s.Nombre,
            Ciudad = s.Ciudad,
            Direccion = s.Direccion,
            Telefono = s.Telefono,
            Activo = s.Activo,
            CreadoEn = ColombiaClock.FromUtc(s.CreadoEn)
        }).ToList();
    }

    public async Task<IReadOnlyList<PerformanceReportItemDto>> GetPerformanceReportDataAsync()
    {
        var evaluaciones = await _context.EvaluacionesCompetencia
            .Include(e => e.Inscripcion)
                .ThenInclude(i => i.Competencia)
            .Include(e => e.Inscripcion)
                .ThenInclude(i => i.Usuario)
            .OrderByDescending(e => e.EvaluadoEn)
            .ToListAsync();

        if (evaluaciones.Count == 0)
            return [];

        var userIds = evaluaciones.Select(e => e.Inscripcion.UsuarioId).Distinct().ToList();
        var ultimasAsistencias = await _context.Asistencias
            .Where(a => userIds.Contains(a.UsuarioId) && a.Presente)
            .GroupBy(a => a.UsuarioId)
            .Select(g => new { UsuarioId = g.Key, Ultima = g.Max(a => a.Entrenamiento.FechaHora) })
            .ToDictionaryAsync(x => x.UsuarioId, x => (DateTime?)x.Ultima);

        return evaluaciones.Select(eval => new PerformanceReportItemDto
        {
            Atleta = $"{eval.Inscripcion.Usuario.Nombre} {eval.Inscripcion.Usuario.Apellido}".Trim(),
            FechaUltimaAsistencia = ultimasAsistencias.GetValueOrDefault(eval.Inscripcion.UsuarioId),
            Competencia = eval.Inscripcion.Competencia.Nombre,
            FechaCompetencia = eval.Inscripcion.Competencia.FechaInicio,
            Observaciones = eval.Comentarios ?? "Sin observaciones"
        }).ToList();
    }

    public async Task<PaymentVoucherDataDto?> GetPaymentVoucherDataAsync(int pagoId)
    {
        var pago = await _context.Pagos
            .Include(p => p.Usuario)
                .ThenInclude(u => u.Sede)
            .Include(p => p.Membresia)
                .ThenInclude(m => m!.PlanMembresia)
            .Include(p => p.AprobadoPor)
            .FirstOrDefaultAsync(p => p.Id == pagoId);

        if (pago == null)
            return null;

        return new PaymentVoucherDataDto
        {
            PagoId = pago.Id,
            UsuarioId = pago.UsuarioId,
            UsuarioNombre = $"{pago.Usuario?.Nombre} {pago.Usuario?.Apellido}".Trim(),
            UsuarioCorreo = pago.Usuario?.Correo ?? string.Empty,
            SedeNombre = pago.Usuario?.Sede?.Nombre ?? "Sede Principal",
            PlanNombre = pago.Membresia?.PlanMembresia?.Nombre ?? "Cuota Deportiva / Cargo Directo",
            FechaInicioMembresia = pago.Membresia?.FechaInicio,
            MontoCOP = pago.MontoCOP,
            Estado = pago.Estado.ToString(),
            FechaPago = pago.FechaPago,
            FechaAprobacion = pago.FechaAprobacion,
            AprobadoPorNombre = pago.AprobadoPor != null
                ? $"{pago.AprobadoPor.Nombre} {pago.AprobadoPor.Apellido}".Trim()
                : null,
            ComentarioRechazo = pago.ComentarioRechazo,
            CodigoVerificacion = $"SPT-{pago.FechaPago:yyyyMM}-{pago.Id:D6}"
        };
    }
}
