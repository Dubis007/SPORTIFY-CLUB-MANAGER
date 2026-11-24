using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Domain.Time;

namespace Sportify.Domain.Rules;

/// <summary>Estado de la mora de una membresía, sin intereses, impuestos ni recargos.</summary>
public sealed record MembershipDebt(
    int MembresiaId,
    int CuotasVencidas,
    decimal ObligacionesVencidasCOP,
    decimal AbonadoAplicadoCOP,
    decimal DeudaCOP,
    decimal ValorCuotaCOP,
    decimal AbonadoCuotaCOP,
    decimal AbonosPendientesCOP,
    decimal SaldoCuotaCOP,
    DateTime FechaCorteMora,
    bool MoraCongelada,
    bool AdmitePagos);

/// <summary>
/// Mora de las membresías. <see cref="Membresia.FechaFin"/> es la fecha hasta la que la membresía está paga: cada
/// periodo del plan (<see cref="PlanMembresia.DuracionDias"/>) que empieza después sin pagarse es una cuota vencida y
/// vale la mensualidad, sin impuestos ni recargos. Los pagos cubren siempre la cuota vencida más antigua, y la mora
/// deja de crecer el día en que la membresía se cancela o la reemplaza una membresía nueva.
/// </summary>
public static class MembershipDebtRules
{
    /// <summary>Duración del periodo cuando el plan no la trae.</summary>
    public const int DefaultPeriodDays = 30;

    /// <summary>Mensualidad cuando la membresía llega sin su plan (la misma base de la liquidación de asistencias).</summary>
    public const decimal DefaultPlanPriceCOP = 50_000m;

    public static int PeriodDays(Membresia m) =>
        m.PlanMembresia is { DuracionDias: > 0 } plan ? plan.DuracionDias : DefaultPeriodDays;

    public static decimal PlanPrice(Membresia m) =>
        m.PlanMembresia is { PrecioCOP: > 0 } plan ? plan.PrecioCOP : DefaultPlanPriceCOP;

    /// <summary>Inicio de la cuota sin pagar más antigua: el día siguiente a la fecha hasta la que la membresía está paga.</summary>
    public static DateTime NextUnpaidPeriodStart(Membresia m) => m.FechaFin.Date.AddDays(1);

    /// <summary>
    /// Inicio de la primera cuota sin pagar que cuesta algo. Un mes liquidado en $0 (caso especial sin asistencias) no
    /// tiene nada que cobrar, así que su periodo se da por cubierto y se pasa al siguiente.
    /// </summary>
    public static DateTime NextChargeablePeriodStart(Membresia m, IEnumerable<LiquidacionMensual> liquidaciones)
    {
        var dias = PeriodDays(m);
        var inicio = NextUnpaidPeriodStart(m);
        // Termina: solo un mes liquidado puede valer $0 (el precio del plan nunca es 0) y las liquidaciones son finitas
        while (PeriodObligation(m, liquidaciones, inicio) <= 0)
            inicio = inicio.AddDays(dias);
        return inicio;
    }

    /// <summary>Avanza la fecha de pago sobre las cuotas siguientes que valen $0, sin cambiar su hora.</summary>
    private static void SkipFreePeriods(Membresia m, IList<LiquidacionMensual> liquidaciones, int dias)
    {
        while (PeriodObligation(m, liquidaciones, NextUnpaidPeriodStart(m)) <= 0)
            m.FechaFin = m.FechaFin.AddDays(dias);
    }

    /// <summary>
    /// Valor de la cuota que empieza en <paramref name="inicioPeriodo"/>: la liquidación de asistencias del mes que
    /// ocupa la mayor parte del periodo (el de su punto medio), la de esta membresía o una sin membresía asociada, o
    /// si no hay, la mensualidad del plan. Con el día de inicio, un plan de 30 días que empieza el 1 de octubre tendría
    /// dos cuotas en octubre (la del 1 y la del 31) y cobraría dos veces esa liquidación; por eso un mes que ya le tocó
    /// a la cuota anterior no se repite. El valor va en pesos enteros: ver <see cref="WholePesos"/>.
    /// </summary>
    public static decimal PeriodObligation(Membresia m, IEnumerable<LiquidacionMensual> liquidaciones, DateTime inicioPeriodo)
    {
        var dias = PeriodDays(m);
        var mes = AddDaysClamped(inicioPeriodo.Date, dias / 2);
        var mesCuotaAnterior = AddDaysClamped(inicioPeriodo.Date, dias / 2 - dias);
        if (mes.Year == mesCuotaAnterior.Year && mes.Month == mesCuotaAnterior.Month)
            return WholePesos(PlanPrice(m));

        var liquidacion = liquidaciones.FirstOrDefault(l =>
            l.Anio == mes.Year
            && l.Mes == mes.Month
            && (l.MembresiaId == null || l.MembresiaId == m.Id));

        return WholePesos(liquidacion?.MontoLiquidadoCOP ?? PlanPrice(m));
    }

    /// <summary>
    /// La cuota se cobra en pesos enteros, como la muestran los paneles. La liquidación del caso especial
    /// ((precio / 30) × días) queda con centavos, y con ellos el monto exacto no se podía escribir: el contador tecleaba
    /// los 11.667 que veía y el servidor esperaba 11.666,67. Además el formulario multipart se lee con la cultura del
    /// servidor (es-CO), donde "11666.67" se toma como 1.166.667.
    /// </summary>
    private static decimal WholePesos(decimal valor) => Math.Round(valor, 0, MidpointRounding.AwayFromZero);

    /// <summary>Suma días sin salirse del rango de <see cref="DateTime"/> (una fecha sin asignar vale el año 1).</summary>
    private static DateTime AddDaysClamped(DateTime fecha, int dias)
    {
        if (dias < 0 && (fecha - DateTime.MinValue).TotalDays < -dias)
            return DateTime.MinValue;
        if (dias > 0 && (DateTime.MaxValue - fecha).TotalDays < dias)
            return DateTime.MaxValue.Date;
        return fecha.AddDays(dias);
    }

    /// <summary>
    /// Hasta qué día corre la mora: el de la cancelación, el inicio de la membresía que la reemplazó (la siguiente
    /// que se creó) o hoy. Devuelve también si la mora quedó congelada por alguno de los dos primeros motivos.
    /// </summary>
    public static (DateTime Corte, bool Congelada) ResolveAccrualEnd(
        Membresia m,
        IEnumerable<Membresia> membresiasDelUsuario,
        DateTime hoyColombia)
    {
        var corte = hoyColombia.Date;
        var congelada = false;

        if (m.Estado == EstadoMembresia.SUSPENDIDA)
        {
            // Las canceladas antes de existir FechaCancelacion conservan la fecha de su último cambio
            var cancelacion = (m.FechaCancelacion ?? m.ActualizadoEn).Date;
            if (cancelacion < corte)
                corte = cancelacion;
            congelada = true;
        }

        var siguiente = membresiasDelUsuario
            .Where(o => o.Id > m.Id)
            .OrderBy(o => o.Id)
            .FirstOrDefault();
        if (siguiente is not null)
        {
            if (siguiente.FechaInicio.Date < corte)
                corte = siguiente.FechaInicio.Date;
            congelada = true;
        }

        return (corte, congelada);
    }

    /// <summary>Calcula la mora de una membresía con sus pagos, las liquidaciones del titular y las demás membresías.</summary>
    public static MembershipDebt Evaluate(
        Membresia m,
        IEnumerable<Membresia> membresiasDelUsuario,
        IEnumerable<Pago> pagosDeLaMembresia,
        IEnumerable<LiquidacionMensual> liquidaciones,
        DateTime ahoraColombia)
    {
        var liquidacionesLista = liquidaciones as IList<LiquidacionMensual> ?? liquidaciones.ToList();
        var dias = PeriodDays(m);
        var (corte, congelada) = ResolveAccrualEnd(m, membresiasDelUsuario, ahoraColombia);

        // Una cuota por cada periodo que empezó sin pagarse antes del corte, menos los de un mes liquidado en $0
        var diasVencidos = (corte - m.FechaFin.Date).Days;
        var periodos = diasVencidos > 0 ? (int)Math.Ceiling(diasVencidos / (double)dias) : 0;
        var inicio = NextUnpaidPeriodStart(m);
        var cuotas = 0;
        var obligaciones = 0m;
        for (var k = 0; k < periodos; k++)
        {
            var valorPeriodo = PeriodObligation(m, liquidacionesLista, inicio.AddDays(k * dias));
            if (valorPeriodo <= 0)
                continue;
            cuotas++;
            obligaciones += valorPeriodo;
        }

        // El próximo pago cubre la primera cuota que cuesta algo
        var valorCuota = PeriodObligation(m, liquidacionesLista, NextChargeablePeriodStart(m, liquidacionesLista));

        // Reglas que ya existían para la membresía vigente: la marcada VENCIDA debe al menos una cuota, y la
        // PENDIENTE entra en mora a partir del día 16 del mes (la mensualidad se paga los primeros 15 días)
        if (periodos == 0 && !congelada
            && (m.Estado == EstadoMembresia.VENCIDA
                || (m.Estado == EstadoMembresia.PENDIENTE && ColombiaClock.IsPastMonthlyPaymentCutoff(ahoraColombia))))
        {
            cuotas = 1;
            obligaciones = valorCuota;
        }
        var abonado = Math.Max(0m, m.AbonadoPeriodoAbiertoCOP);
        var abonadoAplicado = cuotas > 0 ? Math.Min(abonado, obligaciones) : 0m;
        var abonosPendientes = pagosDeLaMembresia
            .Where(p => p.TipoPago == TipoPago.ABONO_PARCIAL && p.Estado == EstadoPago.PENDIENTE && p.EliminadoEn == null)
            .Sum(p => p.MontoCOP);

        return new MembershipDebt(
            MembresiaId: m.Id,
            CuotasVencidas: cuotas,
            ObligacionesVencidasCOP: obligaciones,
            AbonadoAplicadoCOP: abonadoAplicado,
            DeudaCOP: Math.Max(0m, obligaciones - abonadoAplicado),
            ValorCuotaCOP: valorCuota,
            AbonadoCuotaCOP: abonado,
            AbonosPendientesCOP: abonosPendientes,
            SaldoCuotaCOP: Math.Max(0m, valorCuota - abonado - abonosPendientes),
            FechaCorteMora: corte,
            MoraCongelada: congelada,
            // Una membresía cancelada o reemplazada solo recibe pagos mientras le queden cuotas vencidas
            AdmitePagos: !congelada || cuotas > 0);
    }

    /// <summary>
    /// Aplica un pago aprobado. MENSUALIDAD_TOTAL cubre la cuota sin pagar más antigua; ABONO_PARCIAL se acumula y
    /// cubre esa cuota cuando alcanza su valor (lo que sobra sigue con la siguiente). COMPETENCIA y OTRO no afectan la
    /// membresía. Devuelve true si la membresía cambió.
    /// </summary>
    public static bool ApplyApprovedPayment(
        Membresia m,
        TipoPago tipoPago,
        decimal montoCOP,
        IEnumerable<LiquidacionMensual> liquidaciones,
        IEnumerable<Membresia> membresiasDelUsuario,
        DateTime ahoraColombia)
    {
        if (tipoPago is not (TipoPago.MENSUALIDAD_TOTAL or TipoPago.ABONO_PARCIAL))
            return false;

        var liquidacionesLista = liquidaciones as IList<LiquidacionMensual> ?? liquidaciones.ToList();
        var dias = PeriodDays(m);

        // Las cuotas de un mes liquidado en $0 no se cobran: el pago va a la primera que cuesta algo
        SkipFreePeriods(m, liquidacionesLista, dias);

        if (tipoPago == TipoPago.MENSUALIDAD_TOTAL)
        {
            // La mensualidad también se acepta por el precio del plan: si la cuota valía menos (liquidación por
            // asistencias), lo que sobra queda abonado a la siguiente en lugar de perderse
            var valorCubierto = PeriodObligation(m, liquidacionesLista, NextUnpaidPeriodStart(m));
            m.FechaFin = m.FechaFin.AddDays(dias);
            if (montoCOP > valorCubierto)
                m.AbonadoPeriodoAbiertoCOP += montoCOP - valorCubierto;
        }
        else
        {
            m.AbonadoPeriodoAbiertoCOP += montoCOP;
        }

        while (true)
        {
            SkipFreePeriods(m, liquidacionesLista, dias);
            var valorCuota = PeriodObligation(m, liquidacionesLista, NextUnpaidPeriodStart(m));
            if (m.AbonadoPeriodoAbiertoCOP < valorCuota)
                break;

            m.AbonadoPeriodoAbiertoCOP -= valorCuota;
            m.FechaFin = m.FechaFin.AddDays(dias);
        }

        // La cancelada o reemplazada no se reactiva aunque se pague su saldo; las demás se activan solo cuando quedan
        // al día. Mientras deba cuotas el carnet sale inactivo, salvo autorización para entrenar en mora
        var (_, congelada) = ResolveAccrualEnd(m, membresiasDelUsuario, ahoraColombia);
        if (!congelada && m.FechaFin.Date >= ahoraColombia.Date)
            m.Estado = EstadoMembresia.ACTIVA;

        return true;
    }
}
