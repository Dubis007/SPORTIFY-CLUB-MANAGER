using Sportify.Domain.Enums;

namespace Sportify.Infrastructure.Agents;

/// <summary>Lo que el vigilante "percibe" de una membresía.</summary>
public record MembresiaPercibida(int Id, int UsuarioId, string Usuario, EstadoMembresia Estado, DateTime FechaFin);

/// <summary>Lo que el vigilante "percibe" de un pago.</summary>
public record PagoPercibido(int Id, int UsuarioId, string Usuario, EstadoPago Estado, DateTime FechaPago, decimal MontoCOP);

/// <summary>Acción que dispara una regla condición → acción.</summary>
public record AccionReactiva(string Regla, string Tipo, string Entidad, int EntidadId, string Mensaje, bool MarcarVencida);

/// <summary>
/// Agente REACTIVO SIMPLE: tabla de reglas condición → acción.
/// No guarda un modelo del mundo ni planifica: en cada ciclo mira la percepción actual y reacciona.
/// Es una función pura para poder probarla sin base de datos.
/// </summary>
public static class MembershipRules
{
    public const int DiasAvisoVencimiento = 3;
    public const int DiasPagoEstancado = 5;

    public const string TipoVencida = "MEMBRESIA_VENCIDA";
    public const string TipoPorVencer = "POR_VENCER";
    public const string TipoPagoEstancado = "PAGO_ESTANCADO";

    /// <param name="yaNotificados">Pares (Tipo, EntidadId) ya avisados, para no repetir alertas.</param>
    public static IReadOnlyList<AccionReactiva> Evaluar(
        IEnumerable<MembresiaPercibida> membresias,
        IEnumerable<PagoPercibido> pagos,
        DateTime ahora,
        ISet<(string Tipo, int EntidadId)> yaNotificados)
    {
        var acciones = new List<AccionReactiva>();

        foreach (var m in membresias.Where(m => m.Estado == EstadoMembresia.ACTIVA))
        {
            // R1: membresía ACTIVA que ya pasó su fecha fin → marcarla VENCIDA
            if (m.FechaFin < ahora)
            {
                acciones.Add(new AccionReactiva("R1", TipoVencida, "Membresia", m.Id,
                    $"Membresía #{m.Id} de {m.Usuario} venció el {m.FechaFin:yyyy-MM-dd}: estado ACTIVA → VENCIDA.",
                    MarcarVencida: true));
            }
            // R2: vence en los próximos N días → alerta POR_VENCER (una sola vez)
            else if (m.FechaFin <= ahora.AddDays(DiasAvisoVencimiento)
                     && !yaNotificados.Contains((TipoPorVencer, m.Id)))
            {
                var dias = Math.Max(0, (int)Math.Ceiling((m.FechaFin - ahora).TotalDays));
                acciones.Add(new AccionReactiva("R2", TipoPorVencer, "Membresia", m.Id,
                    $"Membresía #{m.Id} de {m.Usuario} vence en {dias} día(s) ({m.FechaFin:yyyy-MM-dd}).",
                    MarcarVencida: false));
            }
        }

        // R3: pago PENDIENTE de revisión hace más de N días → alerta al contador (una sola vez)
        foreach (var p in pagos.Where(p => p.Estado == EstadoPago.PENDIENTE
                                        && p.FechaPago < ahora.AddDays(-DiasPagoEstancado)
                                        && !yaNotificados.Contains((TipoPagoEstancado, p.Id))))
        {
            var dias = (int)(ahora - p.FechaPago).TotalDays;
            acciones.Add(new AccionReactiva("R3", TipoPagoEstancado, "Pago", p.Id,
                $"Pago #{p.Id} de {p.Usuario} por {p.MontoCOP:N0} COP lleva {dias} días pendiente de revisión.",
                MarcarVencida: false));
        }

        return acciones;
    }
}
