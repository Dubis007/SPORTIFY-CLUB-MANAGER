namespace Sportify.Infrastructure.Agents;

public record PasoTraza(int Paso, string Tipo, string Contenido);

public record EvaluacionRiesgo(int Puntaje, string? Accion, string Prioridad, string Justificacion);

/// <summary>
/// Planificador deliberativo SIN LLM (modo simulado). Sigue el mismo ciclo
/// meta → consultar herramientas → evaluar utilidad → proponer, con una función de riesgo explícita.
/// Se usa cuando no hay ANTHROPIC_API_KEY o cuando el modelo no puede responder.
/// </summary>
public class RulePlanner
{
    private readonly RetentionTools _tools;

    public RulePlanner(RetentionTools tools)
    {
        _tools = tools;
    }

    /// <summary>Función de utilidad: cuanto más alto el puntaje, más probable es que el miembro abandone.</summary>
    public static EvaluacionRiesgo EvaluarRiesgo(MiembroPorVencer m, ResumenAsistencia a, ResumenPagos p)
    {
        var puntaje = 0;
        var motivos = new List<string>();

        if (m.Estado == "VENCIDA") { puntaje += 45; motivos.Add($"membresía vencida hace {-m.DiasRestantes} día(s)"); }
        else if (m.DiasRestantes <= 3) { puntaje += 40; motivos.Add($"vence en {m.DiasRestantes} día(s)"); }
        else if (m.DiasRestantes <= 7) { puntaje += 25; motivos.Add($"vence en {m.DiasRestantes} días"); }
        else { puntaje += 10; motivos.Add($"vence en {m.DiasRestantes} días"); }

        if (a.Presentes == 0) { puntaje += 35; motivos.Add($"sin asistencias en {a.Dias} días"); }
        else if (a.Presentes < 4) { puntaje += 20; motivos.Add($"solo {a.Presentes} asistencia(s) en {a.Dias} días"); }
        else motivos.Add($"{a.Presentes} asistencias en {a.Dias} días");

        if (p.Rechazados > 0) { puntaje += 10 * Math.Min(p.Rechazados, 3); motivos.Add($"{p.Rechazados} pago(s) rechazado(s)"); }
        if (p.Pendientes > 0) { puntaje += 5; motivos.Add($"{p.Pendientes} pago(s) pendiente(s)"); }

        puntaje = Math.Min(puntaje, 100);
        var justificacion = $"Riesgo {puntaje}/100: {string.Join(", ", motivos)}.";

        return puntaje switch
        {
            >= 70 => new EvaluacionRiesgo(puntaje, "EXTENDER_GRACIA_7_DIAS", "ALTA", justificacion),
            >= 45 => new EvaluacionRiesgo(puntaje, "CONTACTAR", "MEDIA", justificacion),
            >= 30 => new EvaluacionRiesgo(puntaje, "OFRECER_CAMBIO_PLAN", "BAJA", justificacion),
            _ => new EvaluacionRiesgo(puntaje, null, "BAJA", justificacion),
        };
    }

    public async Task<(List<PasoTraza> Traza, List<PropuestaDto> Propuestas, string Resumen)> PlanificarAsync(string meta, CancellationToken ct = default)
    {
        var traza = new List<PasoTraza>();
        var propuestas = new List<PropuestaDto>();
        void Paso(string tipo, string contenido) => traza.Add(new PasoTraza(traza.Count + 1, tipo, contenido));

        Paso("razonamiento", $"Meta: {meta.TrimEnd('.')}. Primero busco a quién se le vence (o venció) la membresía en los próximos 10 días.");
        var candidatos = await _tools.ListarMembresiasPorVencerAsync(10, ct);
        Paso("herramienta", "listar_membresias_por_vencer(dias=10)");
        Paso("observacion", $"{candidatos.Count} miembro(s) candidato(s).");

        foreach (var m in candidatos)
        {
            var asistencia = await _tools.HistorialAsistenciaAsync(m.UsuarioId, 30, ct);
            Paso("herramienta", $"historial_asistencia(usuarioId={m.UsuarioId}, dias=30)");
            var pagos = await _tools.HistorialPagosAsync(m.UsuarioId, ct);
            Paso("herramienta", $"historial_pagos(usuarioId={m.UsuarioId})");

            var eval = EvaluarRiesgo(m, asistencia, pagos);
            Paso("razonamiento", $"{m.Nombre}: {eval.Justificacion}");

            if (eval.Accion is null) continue;
            var (propuesta, error) = await _tools.ProponerAccionAsync(m.UsuarioId, eval.Accion, eval.Prioridad, eval.Justificacion, "simulado", ct);
            Paso("herramienta", $"proponer_accion(usuarioId={m.UsuarioId}, accion={eval.Accion}, prioridad={eval.Prioridad})");
            Paso("observacion", error ?? $"Propuesta #{propuesta!.Id} registrada, pendiente de aprobación.");
            if (propuesta != null) propuestas.Add(propuesta);
        }

        var resumen = candidatos.Count == 0
            ? "No hay membresías por vencer en los próximos 10 días: no se proponen acciones."
            : $"Analicé {candidatos.Count} miembro(s) y propuse {propuestas.Count} acción(es). Requieren aprobación del administrador.";
        Paso("respuesta", resumen);
        return (traza, propuestas, resumen);
    }
}
