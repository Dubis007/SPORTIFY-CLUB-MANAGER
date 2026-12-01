using Microsoft.EntityFrameworkCore;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Infrastructure.Persistence;

namespace Sportify.Infrastructure.Agents;

public record ResultadoDatosDemo(int MiembrosCreados, int MiembrosReiniciados, int Membresias, int Pagos, int Asistencias, string Contrasena);

/// <summary>
/// Carga (o reinicia) miembros ficticios con situaciones variadas para demostrar los dos agentes.
/// Las fechas se calculan desde "ahora", así que al volver a ejecutarlo la demo queda igual que la primera vez.
/// Solo toca usuarios con correo demo.*@sportify.com y entrenamientos titulados "[Demo] ...".
/// </summary>
public class DemoDataSeeder
{
    public const string PrefijoCorreo = "demo.";
    public const string DominioCorreo = "@sportify.com";
    public const string PrefijoEntrenamiento = "[Demo]";
    public const string Contrasena = "Demo123!";
    private const int SesionesPasadas = 15;
    private const string PatronCorreo = PrefijoCorreo + "%";
    private const string PatronEntrenamiento = PrefijoEntrenamiento + "%";

    /// <summary>Un caso de demostración: cómo está la membresía y qué historial tiene el miembro.</summary>
    /// <param name="DiasFin">Días desde hoy hasta la fecha fin (negativo = ya pasó).</param>
    /// <param name="Estado">Estado guardado. Una ACTIVA con fecha pasada es justo lo que corrige el vigilante (R1).</param>
    /// <param name="DiasPagoPendiente">Si tiene valor, agrega un pago PENDIENTE de hace esos días (R3 si son más de 5).</param>
    private record Caso(string Nombre, string Apellido, int PlanId, double DiasFin, EstadoMembresia Estado,
        int Asistencias, int PagosRechazados, int? DiasPagoPendiente);

    // Resultado esperado con el asesor en modo simulado (ver RulePlanner.EvaluarRiesgo):
    private static readonly Caso[] Casos =
    [
        // Vigilante R1 (vencidas que siguen ACTIVAS) → luego el asesor: ALTA
        new("Laura", "Gómez", 1, -2, EstadoMembresia.ACTIVA, 0, 0, null),       // 45 + 35 = 80 → EXTENDER_GRACIA
        new("Andrés", "Rojas", 2, -1, EstadoMembresia.ACTIVA, 2, 1, null),      // 45 + 20 + 10 = 75 → EXTENDER_GRACIA
        // Vigilante R2 (vence en ≤ 3 días)
        new("Camila", "Torres", 1, 2, EstadoMembresia.ACTIVA, 0, 0, null),      // 40 + 35 = 75 → EXTENDER_GRACIA
        new("Sofía", "Mejía", 2, 1, EstadoMembresia.ACTIVA, 3, 0, 6),           // 40 + 20 + 5 = 65 → CONTACTAR (y R3)
        new("Julián", "Herrera", 2, 3, EstadoMembresia.ACTIVA, 6, 0, null),     // 40 → OFRECER_CAMBIO_PLAN
        // Por vencer en 4–10 días
        new("Valentina", "Ríos", 1, 6, EstadoMembresia.ACTIVA, 1, 0, 2),        // 25 + 20 + 5 = 50 → CONTACTAR
        new("Daniela", "Castro", 2, 9, EstadoMembresia.ACTIVA, 0, 2, null),     // 10 + 35 + 20 = 65 → CONTACTAR
        new("Santiago", "Moreno", 1, 5, EstadoMembresia.ACTIVA, 10, 0, null),   // 25 → sin acción (asiste mucho)
        // Fuera del alcance del asesor
        new("Felipe", "Vargas", 1, 25, EstadoMembresia.ACTIVA, 7, 0, 8),        // solo vigilante R3: pago estancado
        new("Natalia", "Ortiz", 2, 20, EstadoMembresia.ACTIVA, 12, 0, null),    // al día
        new("Tomás", "Jiménez", 1, 28, EstadoMembresia.ACTIVA, 8, 0, null),     // al día
        new("Miguel", "Ruiz", 1, -20, EstadoMembresia.VENCIDA, 0, 1, null),     // vencida hace mucho: ya no entra
    ];

    private readonly SportifyDbContext _context;

    public DemoDataSeeder(SportifyDbContext context)
    {
        _context = context;
    }

    public async Task<ResultadoDatosDemo> CargarAsync(CancellationToken ct = default)
    {
        var ahora = DateTime.UtcNow;
        await using var tx = await _context.Database.BeginTransactionAsync(ct);

        // 1) Usuarios demo: crear los que falten (rol MIEMBRO)
        // Nota: el proveedor MySQL (rc) no traduce lista.Contains(...) ni StartsWith a SQL; se filtra con LIKE.
        var correos = Casos.Select(CorreoDe).ToHashSet();
        var existentes = (await _context.Usuarios.Where(u => EF.Functions.Like(u.Correo, PatronCorreo)).ToListAsync(ct))
            .Where(u => correos.Contains(u.Correo)).ToList();
        var hash = BCrypt.Net.BCrypt.HashPassword(Contrasena);
        var sedeId = await _context.Sedes.Select(s => (int?)s.Id).OrderBy(id => id).FirstOrDefaultAsync(ct)
                     ?? throw new InvalidOperationException("No hay sedes registradas.");
        var rolMiembro = await _context.Roles.FirstOrDefaultAsync(r => r.Nombre == "MIEMBRO", ct)
                         ?? throw new InvalidOperationException("No existe el rol MIEMBRO.");

        var nuevos = new List<Usuario>();
        foreach (var caso in Casos)
        {
            if (existentes.Any(u => u.Correo == CorreoDe(caso))) continue;
            var u = new Usuario { Nombre = caso.Nombre, Apellido = caso.Apellido, Correo = CorreoDe(caso), ContrasenaHash = hash, SedeId = sedeId };
            u.UsuarioRoles.Add(new UsuarioRol { Usuario = u, RolId = rolMiembro.Id });
            nuevos.Add(u);
        }
        _context.Usuarios.AddRange(nuevos);
        await _context.SaveChangesAsync(ct);

        var usuarios = existentes.Concat(nuevos).ToDictionary(u => u.Correo);
        var ids = usuarios.Values.Select(u => u.Id).ToHashSet();

        // 2) Borrar el historial anterior de los usuarios demo (orden por claves foráneas)
        _context.PropuestasAgente.RemoveRange((await _context.PropuestasAgente
            .Where(p => EF.Functions.Like(p.Usuario.Correo, PatronCorreo)).ToListAsync(ct)).Where(p => ids.Contains(p.UsuarioId)));
        _context.Pagos.RemoveRange((await _context.Pagos.IgnoreQueryFilters()
            .Where(p => EF.Functions.Like(p.Usuario.Correo, PatronCorreo)).ToListAsync(ct)).Where(p => ids.Contains(p.UsuarioId)));
        await _context.SaveChangesAsync(ct);
        _context.Membresias.RemoveRange((await _context.Membresias
            .Where(m => EF.Functions.Like(m.Usuario.Correo, PatronCorreo)).ToListAsync(ct)).Where(m => ids.Contains(m.UsuarioId)));
        _context.Entrenamientos.RemoveRange(await _context.Entrenamientos.IgnoreQueryFilters()
            .Where(e => EF.Functions.Like(e.Titulo, PatronEntrenamiento)).ToListAsync(ct)); // en cascada borra sus asistencias
        await _context.SaveChangesAsync(ct);

        // 3) Sesiones pasadas (últimos 30 días) para registrar asistencias
        var entrenadorId = await _context.UsuarioRoles.Where(ur => ur.Rol.Nombre == "ENTRENADOR")
                               .Select(ur => (int?)ur.UsuarioId).FirstOrDefaultAsync(ct)
                           ?? await _context.Usuarios.Select(u => u.Id).OrderBy(id => id).FirstAsync(ct);
        var sesiones = Enumerable.Range(0, SesionesPasadas).Select(i =>
        {
            var inicio = ahora.Date.AddDays(-29 + i * 2).AddHours(23); // 18:00 hora Colombia; la última fue ayer
            return new Entrenamiento
            {
                SedeId = sedeId, EntrenadorId = entrenadorId,
                Titulo = $"{PrefijoEntrenamiento} Entrenamiento funcional {i + 1}",
                Descripcion = "Sesión ficticia para la demostración de los agentes",
                FechaHora = inicio, FechaFin = inicio.AddHours(1), CapacidadMaxima = 25, Estado = "FINALIZADO",
            };
        }).ToList();
        _context.Entrenamientos.AddRange(sesiones);
        await _context.SaveChangesAsync(ct);

        // 4) Membresía, pagos y asistencias de cada caso
        var planes = await _context.PlanesMembresia.ToDictionaryAsync(p => p.Id, ct);
        int membresias = 0, pagos = 0, asistencias = 0;
        foreach (var caso in Casos)
        {
            var usuario = usuarios[CorreoDe(caso)];
            var plan = planes.GetValueOrDefault(caso.PlanId) ?? planes.Values.First();
            // Restar una hora deja "vence en N días" exacto (el asesor redondea hacia arriba)
            var fechaFin = ahora.AddDays(caso.DiasFin).AddHours(caso.DiasFin > 0 ? -1 : 0);
            var membresia = new Membresia
            {
                UsuarioId = usuario.Id, PlanMembresiaId = plan.Id,
                FechaInicio = fechaFin.AddDays(-plan.DuracionDias), FechaFin = fechaFin, Estado = caso.Estado,
            };
            _context.Membresias.Add(membresia);
            membresias++;

            // Pago aprobado del periodo actual
            _context.Pagos.Add(new Pago
            {
                UsuarioId = usuario.Id, Membresia = membresia, MontoCOP = plan.PrecioCOP, Estado = EstadoPago.APROBADO,
                FechaPago = membresia.FechaInicio, FechaAprobacion = membresia.FechaInicio.AddDays(1),
            });
            pagos++;

            for (var r = 0; r < caso.PagosRechazados; r++)
            {
                _context.Pagos.Add(new Pago
                {
                    UsuarioId = usuario.Id, Membresia = membresia, MontoCOP = plan.PrecioCOP, Estado = EstadoPago.RECHAZADO,
                    FechaPago = membresia.FechaInicio.AddDays(-3 - r), ComentarioRechazo = "Comprobante ilegible (dato de demostración)",
                });
                pagos++;
            }

            if (caso.DiasPagoPendiente is int dias)
            {
                _context.Pagos.Add(new Pago
                {
                    UsuarioId = usuario.Id, Membresia = membresia, MontoCOP = plan.PrecioCOP, Estado = EstadoPago.PENDIENTE,
                    FechaPago = ahora.AddDays(-dias),
                });
                pagos++;
            }

            // Asistencias: las sesiones más recientes primero
            foreach (var sesion in sesiones.OrderByDescending(s => s.FechaHora).Take(caso.Asistencias))
            {
                _context.Asistencias.Add(new Asistencia { UsuarioId = usuario.Id, EntrenamientoId = sesion.Id, FechaRegistro = sesion.FechaHora, Presente = true });
                asistencias++;
            }
        }
        await _context.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return new ResultadoDatosDemo(nuevos.Count, existentes.Count, membresias, pagos, asistencias, Contrasena);
    }

    private static string CorreoDe(Caso c) => $"{PrefijoCorreo}{Normalizar(c.Nombre)}.{Normalizar(c.Apellido)}{DominioCorreo}";

    private static string Normalizar(string s) => new string(s.ToLowerInvariant()
        .Normalize(System.Text.NormalizationForm.FormD)
        .Where(ch => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) != System.Globalization.UnicodeCategory.NonSpacingMark)
        .ToArray());
}
