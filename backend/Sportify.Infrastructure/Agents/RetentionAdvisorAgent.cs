using System.Text.Json;
using Anthropic;
using Anthropic.Models.Beta.Messages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Infrastructure.Persistence;

namespace Sportify.Infrastructure.Agents;

public record ResultadoAsesor(string Modo, string Meta, List<PasoTraza> Traza, string Resumen, List<PropuestaDto> Propuestas, string? Nota);

/// <summary>
/// Agente DELIBERATIVO (basado en metas) con el ciclo ReAct: razonar → actuar (herramienta) → observar → repetir.
/// Claude es el "cerebro"; las herramientas son RetentionTools. El resultado son PROPUESTAS que un
/// administrador aprueba o rechaza (semiautomático). Sin API key, usa RulePlanner (modo simulado).
/// </summary>
public class RetentionAdvisorAgent
{
    public const string NombreAgente = "ASESOR_RETENCION";
    public const string Modelo = "claude-opus-5-5";
    private const int MaxIteraciones = 8;
    private const string MetaPorDefecto = "Reducir el abandono del próximo mes: detectar miembros en riesgo y proponer una acción para cada uno.";

    private const string SystemPrompt = """
        Eres el asesor de retención de Sportify, un club deportivo en Colombia. Trabajas para el administrador.
        Tu meta la da el administrador en cada mensaje. Para cumplirla:
        1. Usa listar_membresias_por_vencer para encontrar candidatos.
        2. Para cada candidato, consulta historial_asistencia (últimos 30 días) y historial_pagos.
        3. Decide si el miembro está en riesgo de no renovar y, si lo está, llama proponer_accion con la acción
           más adecuada: EXTENDER_GRACIA_7_DIAS (riesgo alto, p. ej. vencida o a punto de vencer y sin asistir),
           CONTACTAR (riesgo medio) u OFRECER_CAMBIO_PLAN (paga pero casi no usa el plan).
        4. No propongas acciones para miembros que asisten con regularidad y pagan a tiempo.
        Las propuestas no se ejecutan solas: el administrador las aprueba. No inventes datos; usa solo lo que
        devuelven las herramientas. Al terminar, responde en español con un resumen breve (máximo 6 viñetas)
        de a quién propusiste qué y por qué.
        """;

    private readonly SportifyDbContext _context;
    private readonly RetentionTools _tools;
    private readonly RulePlanner _planner;
    private readonly ILogger<RetentionAdvisorAgent> _logger;
    private readonly string? _apiKey;

    public RetentionAdvisorAgent(SportifyDbContext context, RetentionTools tools, RulePlanner planner,
        IConfiguration configuration, ILogger<RetentionAdvisorAgent> logger)
    {
        _context = context;
        _tools = tools;
        _planner = planner;
        _logger = logger;
        _apiKey = configuration["Anthropic:ApiKey"] ?? configuration["ANTHROPIC_API_KEY"];
    }

    public bool TieneLlm => !string.IsNullOrWhiteSpace(_apiKey);

    public async Task<ResultadoAsesor> AnalizarAsync(string? meta, CancellationToken ct = default)
    {
        meta = string.IsNullOrWhiteSpace(meta) ? MetaPorDefecto : meta.Trim();
        if (meta.Length > 500) meta = meta[..500];

        ResultadoAsesor resultado;
        if (!TieneLlm)
        {
            resultado = await SimuladoAsync(meta, "No hay ANTHROPIC_API_KEY configurada: se usó el planificador por reglas.", ct);
        }
        else
        {
            try
            {
                resultado = await ConLlmAsync(meta, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "El asesor con LLM falló; se usa el modo simulado.");
                resultado = await SimuladoAsync(meta, $"El modelo no respondió ({ex.GetType().Name}): se usó el planificador por reglas.", ct);
            }
        }

        await RegistrarTrazaAsync(resultado, ct);
        return resultado;
    }

    private async Task<ResultadoAsesor> SimuladoAsync(string meta, string nota, CancellationToken ct)
    {
        var (traza, propuestas, resumen) = await _planner.PlanificarAsync(meta, ct);
        return new ResultadoAsesor("simulado", meta, traza, resumen, propuestas, nota);
    }

    // ─── Ciclo ReAct con Claude ───────────────────────────────────────────────
    private async Task<ResultadoAsesor> ConLlmAsync(string meta, CancellationToken ct)
    {
        var client = new AnthropicClient { ApiKey = _apiKey };
        var traza = new List<PasoTraza>();
        var propuestas = new List<PropuestaDto>();
        void Paso(string tipo, string contenido) => traza.Add(new PasoTraza(traza.Count + 1, tipo, Recortar(contenido, 1500)));

        List<BetaMessageParam> mensajes = [new BetaUserMessageParam { Content = $"Meta: {meta}" }];
        var resumen = string.Empty;

        for (var iteracion = 1; iteracion <= MaxIteraciones; iteracion++)
        {
            var respuesta = await client.Beta.Messages.Create(new MessageCreateParams
            {
                Model = Modelo,
                MaxTokens = 16000,
                System = SystemPrompt,
                Thinking = new BetaThinkingConfigAdaptive { Display = Display.Summarized },
                OutputConfig = new BetaOutputConfig { Effort = Effort.Medium },
                // Si una petición se rechaza por política, el servidor la reintenta con otro modelo
                Betas = ["server-side-fallback-2026-07-01"],
                Fallbacks = new Default(),
                Tools = Herramientas(),
                Messages = mensajes,
            }, ct);

            // Guardrail: revisar por qué se detuvo antes de usar el contenido
            var stop = (respuesta.StopReason?.ToString() ?? string.Empty).Replace("_", "").ToLowerInvariant();
            if (stop.Contains("refusal"))
                throw new InvalidOperationException("El modelo rechazó la petición (refusal).");

            List<BetaContentBlockParam> contenidoAsistente = [];
            List<BetaContentBlockParam> resultados = [];

            foreach (var bloque in respuesta.Content)
            {
                if (bloque.TryPickThinking(out BetaThinkingBlock? pensamiento))
                {
                    // Se devuelve sin modificar (la firma lo exige) y se muestra en la traza como "razonamiento"
                    contenidoAsistente.Add(new BetaThinkingBlockParam { Thinking = pensamiento.Thinking, Signature = pensamiento.Signature });
                    if (!string.IsNullOrWhiteSpace(pensamiento.Thinking)) Paso("razonamiento", pensamiento.Thinking);
                }
                else if (bloque.TryPickRedactedThinking(out BetaRedactedThinkingBlock? redactado))
                {
                    contenidoAsistente.Add(new BetaRedactedThinkingBlockParam { Data = redactado.Data });
                }
                else if (bloque.TryPickText(out BetaTextBlock? texto))
                {
                    contenidoAsistente.Add(new BetaTextBlockParam { Text = texto.Text });
                    if (!string.IsNullOrWhiteSpace(texto.Text)) resumen = texto.Text;
                }
                else if (bloque.TryPickToolUse(out BetaToolUseBlock? uso))
                {
                    contenidoAsistente.Add(new BetaToolUseBlockParam { ID = uso.ID, Name = uso.Name, Input = uso.Input });
                    var entrada = JsonSerializer.SerializeToElement(uso.Input);
                    Paso("herramienta", $"{uso.Name}({entrada.GetRawText()})");

                    var (salida, esError) = await EjecutarHerramientaAsync(uso.Name, entrada, propuestas, ct);
                    Paso("observacion", salida);
                    resultados.Add(new BetaToolResultBlockParam { ToolUseID = uso.ID, Content = salida, IsError = esError });
                }
            }

            mensajes.Add(new BetaAssistantMessageParam { Content = contenidoAsistente });

            if (resultados.Count == 0)
            {
                if (stop.Contains("maxtokens"))
                    resumen = string.IsNullOrWhiteSpace(resumen) ? "La respuesta se cortó por longitud." : resumen;
                break; // end_turn: el agente considera cumplida la meta
            }

            mensajes.Add(new BetaUserMessageParam { Content = resultados });

            if (iteracion == MaxIteraciones)
                resumen = $"Se alcanzó el límite de {MaxIteraciones} iteraciones. {resumen}".Trim();
        }

        if (string.IsNullOrWhiteSpace(resumen))
            resumen = $"Propuse {propuestas.Count} acción(es); requieren aprobación del administrador.";
        Paso("respuesta", resumen);

        return new ResultadoAsesor("llm", meta, traza, resumen, propuestas, null);
    }

    private static List<BetaToolUnion> Herramientas() =>
    [
        new BetaTool
        {
            Name = "listar_membresias_por_vencer",
            Description = "Lista miembros cuya membresía ACTIVA vence en los próximos N días o que está VENCIDA hace 7 días o menos. Devuelve usuarioId, nombre, plan, estado, fechaFin y diasRestantes.",
            InputSchema = new()
            {
                Properties = new Dictionary<string, JsonElement>
                {
                    ["dias"] = JsonSerializer.SerializeToElement(new { type = "integer", description = "Ventana en días hacia adelante (1 a 30)." }),
                },
                Required = ["dias"],
            },
        },
        new BetaTool
        {
            Name = "historial_asistencia",
            Description = "Resumen de asistencia a entrenamientos de un miembro en los últimos N días: sesiones registradas, presentes y última asistencia.",
            InputSchema = new()
            {
                Properties = new Dictionary<string, JsonElement>
                {
                    ["usuarioId"] = JsonSerializer.SerializeToElement(new { type = "integer" }),
                    ["dias"] = JsonSerializer.SerializeToElement(new { type = "integer", description = "Ventana hacia atrás (7 a 90)." }),
                },
                Required = ["usuarioId", "dias"],
            },
        },
        new BetaTool
        {
            Name = "historial_pagos",
            Description = "Resumen de pagos de un miembro: cantidad aprobados, rechazados, pendientes y último pago.",
            InputSchema = new()
            {
                Properties = new Dictionary<string, JsonElement>
                {
                    ["usuarioId"] = JsonSerializer.SerializeToElement(new { type = "integer" }),
                },
                Required = ["usuarioId"],
            },
        },
        new BetaTool
        {
            Name = "proponer_accion",
            Description = "Registra una propuesta de retención para un miembro. NO la ejecuta: queda pendiente de aprobación del administrador.",
            InputSchema = new()
            {
                Properties = new Dictionary<string, JsonElement>
                {
                    ["usuarioId"] = JsonSerializer.SerializeToElement(new { type = "integer" }),
                    ["accion"] = JsonSerializer.SerializeToElement(new { type = "string", @enum = RetentionTools.AccionesPermitidas }),
                    ["prioridad"] = JsonSerializer.SerializeToElement(new { type = "string", @enum = RetentionTools.PrioridadesPermitidas }),
                    ["justificacion"] = JsonSerializer.SerializeToElement(new { type = "string", description = "Una o dos frases con los datos que justifican la acción." }),
                },
                Required = ["usuarioId", "accion", "prioridad", "justificacion"],
            },
        },
    ];

    private async Task<(string Salida, bool EsError)> EjecutarHerramientaAsync(string nombre, JsonElement entrada, List<PropuestaDto> propuestas, CancellationToken ct)
    {
        try
        {
            switch (nombre)
            {
                case "listar_membresias_por_vencer":
                    return (Json(await _tools.ListarMembresiasPorVencerAsync(Entero(entrada, "dias", 10), ct)), false);
                case "historial_asistencia":
                    return (Json(await _tools.HistorialAsistenciaAsync(Entero(entrada, "usuarioId", 0), Entero(entrada, "dias", 30), ct)), false);
                case "historial_pagos":
                    return (Json(await _tools.HistorialPagosAsync(Entero(entrada, "usuarioId", 0), ct)), false);
                case "proponer_accion":
                    var (propuesta, error) = await _tools.ProponerAccionAsync(
                        Entero(entrada, "usuarioId", 0), Texto(entrada, "accion"), Texto(entrada, "prioridad"), Texto(entrada, "justificacion"), "llm", ct);
                    if (error != null) return (error, true);
                    if (propuestas.All(p => p.Id != propuesta!.Id)) propuestas.Add(propuesta!);
                    return ($"Propuesta #{propuesta!.Id} registrada, pendiente de aprobación.", false);
                default:
                    return ($"Herramienta desconocida: {nombre}", true);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Error ejecutando la herramienta {Herramienta}", nombre);
            return ($"Error al ejecutar {nombre}: {ex.Message}", true);
        }
    }

    // ─── Aprobación humana (semiautomático) ───────────────────────────────────
    public async Task<PropuestaDto> DecidirAsync(int propuestaId, bool aprobar, int adminId, CancellationToken ct = default)
    {
        var propuesta = await _context.PropuestasAgente.Include(p => p.Usuario).FirstOrDefaultAsync(p => p.Id == propuestaId, ct)
            ?? throw new KeyNotFoundException("Propuesta no encontrada.");
        if (propuesta.Estado != "PENDIENTE_APROBACION")
            throw new InvalidOperationException($"La propuesta ya fue {propuesta.Estado.ToLowerInvariant()}.");

        var ahora = DateTime.UtcNow;
        propuesta.Estado = aprobar ? "APROBADA" : "RECHAZADA";
        propuesta.DecididoPorId = adminId;
        propuesta.DecididoEn = ahora;

        var mensaje = $"Propuesta #{propuesta.Id} ({propuesta.Accion}) {propuesta.Estado.ToLowerInvariant()} por el administrador #{adminId}.";

        // Única acción que modifica datos, y solo después de la aprobación humana
        if (aprobar && propuesta.Accion == "EXTENDER_GRACIA_7_DIAS")
        {
            var membresia = await _context.Membresias
                .Where(m => propuesta.MembresiaId != null ? m.Id == propuesta.MembresiaId : m.UsuarioId == propuesta.UsuarioId)
                .OrderByDescending(m => m.FechaFin)
                .FirstOrDefaultAsync(ct);
            if (membresia != null)
            {
                var base_ = membresia.FechaFin < ahora ? ahora : membresia.FechaFin;
                membresia.FechaFin = base_.AddDays(7);
                if (membresia.Estado == EstadoMembresia.VENCIDA) membresia.Estado = EstadoMembresia.ACTIVA;
                membresia.ActualizadoEn = ahora;
                mensaje += $" Membresía #{membresia.Id} extendida hasta {membresia.FechaFin:yyyy-MM-dd}.";
            }
        }

        _context.AgenteEventos.Add(new AgenteEvento
        {
            Agente = NombreAgente,
            Tipo = aprobar ? "PROPUESTA_APROBADA" : "PROPUESTA_RECHAZADA",
            Entidad = "PropuestaAgente",
            EntidadId = propuesta.Id,
            Mensaje = mensaje,
            CreadoEn = ahora,
        });
        await _context.SaveChangesAsync(ct);
        return RetentionTools.ToDto(propuesta);
    }

    /// <summary>Tracing (LLMOps): se guarda un resumen de cada análisis para auditarlo después.</summary>
    private async Task RegistrarTrazaAsync(ResultadoAsesor r, CancellationToken ct)
    {
        var herramientas = r.Traza.Count(p => p.Tipo == "herramienta");
        _context.AgenteEventos.Add(new AgenteEvento
        {
            Agente = NombreAgente,
            Tipo = "ANALISIS",
            Entidad = "Analisis",
            Mensaje = Recortar($"[{r.Modo}] {herramientas} llamadas a herramientas, {r.Propuestas.Count} propuesta(s). {r.Resumen}", 2000),
            CreadoEn = DateTime.UtcNow,
        });
        await _context.SaveChangesAsync(ct);
    }

    private static readonly JsonSerializerOptions JsonOpciones = new(JsonSerializerDefaults.Web);
    private static string Json(object o) => JsonSerializer.Serialize(o, JsonOpciones);
    private static string Recortar(string s, int max) => s.Length <= max ? s : s[..max] + "…";

    private static int Entero(JsonElement e, string prop, int porDefecto) =>
        e.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) ? n : porDefecto;

    private static string Texto(JsonElement e, string prop) =>
        e.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? string.Empty : string.Empty;
}
