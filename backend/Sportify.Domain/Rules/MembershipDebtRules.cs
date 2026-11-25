using Sportify.Domain.Entities;
using Sportify.Domain.Enums;

namespace Sportify.Domain.Rules;

/// <summary>Cuota de un periodo del plan que está sin pagar.</summary>
public sealed record UnpaidPeriod(DateTime Desde, DateTime Hasta, decimal ValorCOP)
{
    /// <summary>Último día para pagarla sin quedar en mora.</summary>
    public DateTime FechaLimitePago => MembershipDebtRules.PaymentDeadline(Hasta);
}

/// <summary>Estado de cuenta de una membresía, sin intereses, impuestos ni recargos.</summary>
public sealed record MembershipDebt(
    int MembresiaId,
    int CuotasPorPagar,
    decimal PorPagarCOP,
    int CuotasVencidas,
    decimal ObligacionesVencidasCOP,
    decimal AbonadoAplicadoCOP,
    decimal DeudaCOP,
    decimal ValorCuotaCOP,
    decimal AbonadoCuotaCOP,
    decimal AbonosPendientesCOP,
    decimal SaldoCuotaCOP,
    DateTime PeriodoDesde,
    DateTime PeriodoHasta,
    DateTime FechaLimitePago,
    DateTime FechaCorteMora,
    bool MoraCongelada,
    bool AdmitePagos);

/// <summary>
/// Cobro de las membresías por mes vencido: el pago de enero se hace en febrero. <see cref="Membresia.FechaFin"/> es el
/// último día del periodo sin pagar más antiguo (al crear la membresía, el del primero) y cada cuota pagada la mueve un
/// periodo (<see cref="PlanMembresia.DuracionDias"/>). Un periodo que terminó se paga hasta el día 15 siguiente y desde
/// el 16 es una cuota vencida, que vale la mensualidad sin impuestos ni recargos. Los pagos cubren siempre la cuota más
/// antigua. Cuando la membresía se cancela o la reemplaza otra, se cobran los periodos que terminaron hasta ese día; del
/// periodo en curso, solo los días entrenados que se liquidaron como caso especial (un accidente a mitad de mes).
/// </summary>
public static class MembershipDebtRules
{
    /// <summary>Duración del periodo cuando el plan no la trae.</summary>
    public const int DefaultPeriodDays = 30;

    /// <summary>Mensualidad cuando la membresía llega sin su plan (la misma base de la liquidación de asistencias).</summary>
    public const decimal DefaultPlanPriceCOP = 50_000m;

    /// <summary>Las mensualidades se pagan los primeros 15 días del mes.</summary>
    public const int PaymentDeadlineDay = 15;

    /// <summary>Tipo de liquidación que cobra solo los días entrenados: (precio / 30) × días.</summary>
    public const string SpecialCaseSettlement = "CASO_ESPECIAL";

    public static int PeriodDays(Membresia m) =>
        m.PlanMembresia is { DuracionDias: > 0 } plan ? plan.DuracionDias : DefaultPeriodDays;

    public static decimal PlanPrice(Membresia m) =>
        m.PlanMembresia is { PrecioCOP: > 0 } plan ? plan.PrecioCOP : DefaultPlanPriceCOP;

    /// <summary>
    /// Fecha límite para pagar el periodo que termina en <paramref name="finPeriodo"/>: el primer día 15 posterior. Con
    /// un plan de 30 días es el 15 del mes siguiente al que ocupa la mayor parte del periodo.
    /// </summary>
    public static DateTime PaymentDeadline(DateTime finPeriodo)
    {
        var fin = finPeriodo.Date;
        var limiteDelMes = new DateTime(fin.Year, fin.Month, PaymentDeadlineDay);
        return fin < limiteDelMes ? limiteDelMes : limiteDelMes.AddMonths(1);
    }

    /// <summary>Próxima fecha límite de pago: el día 15 de este mes o, si ya pasó, el del siguiente.</summary>
    public static DateTime UpcomingPaymentDeadline(DateTime hoyColombia) => PaymentDeadline(AddDaysClamped(hoyColombia.Date, -1));

    /// <summary>Inicio del periodo sin pagar más antiguo, el que termina en <see cref="Membresia.FechaFin"/>.</summary>
    public static DateTime OldestUnpaidPeriodStart(Membresia m) => PeriodStart(m, m.FechaFin.Date);

    private static DateTime PeriodStart(Membresia m, DateTime finPeriodo) => AddDaysClamped(finPeriodo.Date, 1 - PeriodDays(m));

    /// <summary>
    /// Valor de la cuota que empieza en <paramref name="inicioPeriodo"/>: la liquidación de asistencias del mes que
    /// ocupa la mayor parte del periodo (el de su punto medio), la de esta membresía o una sin membresía asociada, o
    /// si no hay, la mensualidad del plan. Con el día de inicio, un plan de 30 días que empieza el 1 de octubre tendría
    /// dos cuotas en octubre (la del 1 y la del 31) y cobraría dos veces esa liquidación; por eso un mes que ya le tocó
    /// a la cuota anterior no se repite. El valor va en pesos enteros: ver <see cref="WholePesos"/>.
    /// </summary>
    public static decimal PeriodObligation(Membresia m, IEnumerable<LiquidacionMensual> liquidaciones, DateTime inicioPeriodo)
    {
        var mes = MonthOf(MidPoint(m, inicioPeriodo));
        if (mes == PreviousPeriodMonth(m, inicioPeriodo))
            return WholePesos(PlanPrice(m));

        var liquidacion = liquidaciones.FirstOrDefault(l => (l.Anio, l.Mes) == mes && BelongsTo(l, m));

        return WholePesos(liquidacion?.MontoLiquidadoCOP ?? PlanPrice(m));
    }

    private static DateTime MidPoint(Membresia m, DateTime inicioPeriodo) =>
        AddDaysClamped(inicioPeriodo.Date, PeriodDays(m) / 2);

    private static (int Anio, int Mes) MonthOf(DateTime fecha) => (fecha.Year, fecha.Month);

    private static bool BelongsTo(LiquidacionMensual l, Membresia m) => l.MembresiaId == null || l.MembresiaId == m.Id;

    /// <summary>Mes que le tocó a la cuota anterior, o null si el periodo es el primero de la membresía.</summary>
    private static (int Anio, int Mes)? PreviousPeriodMonth(Membresia m, DateTime inicioPeriodo) =>
        m.FechaInicio.Date < AddDaysClamped(inicioPeriodo.Date, -1)
            ? MonthOf(AddDaysClamped(MidPoint(m, inicioPeriodo), -PeriodDays(m)))
            : null;

    /// <summary>
    /// La cuota se cobra en pesos enteros, como la muestran los paneles. La liquidación del caso especial
    /// ((precio / 30) × días) queda con centavos, y con ellos el monto exacto no se podía escribir: el contador tecleaba
    /// los 11.667 que veía y el servidor esperaba 11.666,67.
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
    /// Hasta qué día se cobra: el de la cancelación, el inicio de la membresía que la reemplazó (la siguiente que se
    /// creó) o hoy. Devuelve también si la deuda quedó congelada por alguno de los dos primeros motivos.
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
            var cancelacion = CancellationDate(m);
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

    /// <summary>Las canceladas antes de existir FechaCancelacion conservan la fecha de su último cambio.</summary>
    private static DateTime CancellationDate(Membresia m) => (m.FechaCancelacion ?? m.ActualizadoEn).Date;

    /// <summary>
    /// Membresía que el deportista tenía en ese mes, a la que pertenece su liquidación de asistencias: la más reciente de
    /// las que ya habían empezado y no estaban canceladas antes. El caso especial es de la que se canceló ese mes, aunque
    /// el deportista haya vuelto con otra. Elegir la de mayor FechaFin le asignaba el mes del accidente a la membresía
    /// nueva, o el mes en curso a una cancelada que tenía el corte más lejos.
    /// </summary>
    public static Membresia? ResolveMembershipForMonth(
        IEnumerable<Membresia>? membresias, int anio, int mes, bool casoEspecial = false)
    {
        var todas = membresias?.OrderByDescending(m => m.Id).ToList() ?? [];
        var primerDia = new DateTime(anio, mes, 1);
        var ultimoDia = primerDia.AddMonths(1).AddDays(-1);
        var delMes = todas
            .Where(m => m.FechaInicio.Date <= ultimoDia
                && (m.Estado != EstadoMembresia.SUSPENDIDA || CancellationDate(m) >= primerDia))
            .ToList();

        var cortadaEseMes = casoEspecial
            ? delMes.FirstOrDefault(m => m.Estado == EstadoMembresia.SUSPENDIDA && CancellationDate(m) <= ultimoDia)
            : null;
        return cortadaEseMes ?? delMes.FirstOrDefault() ?? todas.FirstOrDefault();
    }

    private static UnpaidPeriod PeriodEndingAt(Membresia m, IList<LiquidacionMensual> liquidaciones, DateTime finPeriodo)
    {
        var inicio = PeriodStart(m, finPeriodo);
        return new UnpaidPeriod(VisibleStart(m, inicio, finPeriodo), finPeriodo, PeriodObligation(m, liquidaciones, inicio));
    }

    /// <summary>El primer periodo se muestra desde el día en que empezó la membresía.</summary>
    private static DateTime VisibleStart(Membresia m, DateTime inicio, DateTime fin)
    {
        var inicioMembresia = m.FechaInicio.Date;
        return inicioMembresia >= AddDaysClamped(inicio, -1) && inicioMembresia <= fin ? inicioMembresia : inicio;
    }

    /// <summary>
    /// Cuotas que se deben hasta el corte: las de los periodos que ya terminaron y, si la membresía está congelada, los
    /// días entrenados del periodo que quedó a medias. Un mes liquidado en $0 no es una cuota.
    /// </summary>
    private static List<UnpaidPeriod> OwedPeriods(
        Membresia m, IList<LiquidacionMensual> liquidaciones, DateTime corte, bool congelada)
    {
        var cuotas = new List<UnpaidPeriod>();
        var dias = PeriodDays(m);
        var fin = m.FechaFin.Date;
        // El periodo que termina hoy sigue en curso; si la membresía se cortó ese día, ya se completó
        for (; congelada ? fin <= corte : fin < corte; fin = fin.AddDays(dias))
        {
            var periodo = PeriodEndingAt(m, liquidaciones, fin);
            if (periodo.ValorCOP > 0)
                cuotas.Add(periodo);
        }

        if (congelada && TrainedDaysOfOpenPeriod(m, liquidaciones, fin, corte) is { } diasEntrenados)
            cuotas.Add(diasEntrenados);

        return cuotas;
    }

    /// <summary>
    /// Lo que se cobra del periodo en curso de una membresía que no sigue: las liquidaciones de caso especial de los
    /// meses que alcanzó a tocar, menos el que ya se cobró en la cuota anterior. Sin caso especial no se cobra.
    /// </summary>
    private static UnpaidPeriod? TrainedDaysOfOpenPeriod(
        Membresia m, IList<LiquidacionMensual> liquidaciones, DateTime finPeriodo, DateTime corte)
    {
        var inicio = PeriodStart(m, finPeriodo);
        if (inicio > corte)
            return null; // Ya se había pagado por adelantado

        var mesAnterior = PreviousPeriodMonth(m, inicio);
        var desdeMes = MonthOf(inicio);
        var hastaMes = MonthOf(corte);
        var valor = liquidaciones
            .Where(l => l.TipoLiquidacion == SpecialCaseSettlement && BelongsTo(l, m))
            .Select(l => (Mes: (l.Anio, l.Mes), l.MontoLiquidadoCOP))
            .Where(l => l.Mes != mesAnterior && l.Mes.CompareTo(desdeMes) >= 0 && l.Mes.CompareTo(hastaMes) <= 0)
            .Sum(l => l.MontoLiquidadoCOP);

        return valor > 0
            ? new UnpaidPeriod(VisibleStart(m, inicio, finPeriodo), finPeriodo, WholePesos(valor))
            : null;
    }

    /// <summary>
    /// Cuota que cubre el próximo pago: la más antigua sin pagar que cuesta algo, que puede ser la del periodo en curso si
    /// se adelanta. Es null cuando la membresía se canceló o la reemplazaron y ya no debe nada.
    /// </summary>
    private static UnpaidPeriod? NextPeriodToPay(
        Membresia m, IList<LiquidacionMensual> liquidaciones, DateTime corte, bool congelada)
    {
        if (congelada)
            return OwedPeriods(m, liquidaciones, corte, congelada).FirstOrDefault();

        // Termina: solo un mes liquidado puede valer $0 (el precio del plan nunca es 0) y las liquidaciones son finitas
        var dias = PeriodDays(m);
        var periodo = PeriodEndingAt(m, liquidaciones, m.FechaFin.Date);
        while (periodo.ValorCOP <= 0)
            periodo = PeriodEndingAt(m, liquidaciones, periodo.Hasta.AddDays(dias));
        return periodo;
    }

    /// <summary>Calcula el estado de cuenta de una membresía con sus pagos, las liquidaciones del titular y las demás membresías.</summary>
    public static MembershipDebt Evaluate(
        Membresia m,
        IEnumerable<Membresia> membresiasDelUsuario,
        IEnumerable<Pago> pagosDeLaMembresia,
        IEnumerable<LiquidacionMensual> liquidaciones,
        DateTime ahoraColombia)
    {
        var liquidacionesLista = liquidaciones as IList<LiquidacionMensual> ?? liquidaciones.ToList();
        var hoy = ahoraColombia.Date;
        var (corte, congelada) = ResolveAccrualEnd(m, membresiasDelUsuario, ahoraColombia);

        var cuotas = OwedPeriods(m, liquidacionesLista, corte, congelada);
        var vencidas = cuotas.Where(c => hoy > c.FechaLimitePago).ToList();
        var porPagar = cuotas.Where(c => hoy <= c.FechaLimitePago).ToList();
        var proxima = NextPeriodToPay(m, liquidacionesLista, corte, congelada)
            ?? PeriodEndingAt(m, liquidacionesLista, m.FechaFin.Date);

        // Marcarla VENCIDA a mano exige ya la cuota más antigua, sin esperar a la fecha límite
        if (vencidas.Count == 0 && !congelada && m.Estado == EstadoMembresia.VENCIDA)
        {
            vencidas.Add(proxima);
            porPagar.Remove(proxima);
        }

        var obligacionesVencidas = vencidas.Sum(c => c.ValorCOP);
        var obligacionesPorPagar = porPagar.Sum(c => c.ValorCOP);
        var abonado = Math.Max(0m, m.AbonadoPeriodoAbiertoCOP);
        var abonadoAplicado = vencidas.Count > 0 ? Math.Min(abonado, obligacionesVencidas) : 0m;
        var abonadoPorPagar = vencidas.Count > 0 ? 0m : Math.Min(abonado, obligacionesPorPagar);
        var abonosPendientes = pagosDeLaMembresia
            .Where(p => p.TipoPago == TipoPago.ABONO_PARCIAL && p.Estado == EstadoPago.PENDIENTE && p.EliminadoEn == null)
            .Sum(p => p.MontoCOP);

        return new MembershipDebt(
            MembresiaId: m.Id,
            CuotasPorPagar: porPagar.Count,
            PorPagarCOP: obligacionesPorPagar - abonadoPorPagar,
            CuotasVencidas: vencidas.Count,
            ObligacionesVencidasCOP: obligacionesVencidas,
            AbonadoAplicadoCOP: abonadoAplicado,
            DeudaCOP: Math.Max(0m, obligacionesVencidas - abonadoAplicado),
            ValorCuotaCOP: proxima.ValorCOP,
            AbonadoCuotaCOP: abonado,
            AbonosPendientesCOP: abonosPendientes,
            SaldoCuotaCOP: Math.Max(0m, proxima.ValorCOP - abonado - abonosPendientes),
            PeriodoDesde: proxima.Desde,
            PeriodoHasta: proxima.Hasta,
            FechaLimitePago: proxima.FechaLimitePago,
            FechaCorteMora: corte,
            MoraCongelada: congelada,
            // Una membresía cancelada o reemplazada solo recibe pagos mientras le queden cuotas
            AdmitePagos: !congelada || cuotas.Count > 0);
    }

    /// <summary>Vigente y sin cuotas vencidas: el deportista puede entrenar con el carnet activo.</summary>
    public static bool IsInGoodStanding(
        Membresia m,
        IEnumerable<Membresia> membresiasDelUsuario,
        IEnumerable<LiquidacionMensual> liquidaciones,
        DateTime ahoraColombia)
    {
        if (m.Estado != EstadoMembresia.ACTIVA)
            return false;

        var cuenta = Evaluate(m, membresiasDelUsuario, [], liquidaciones, ahoraColombia);
        return cuenta.CuotasVencidas == 0 && !cuenta.MoraCongelada;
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
        var (corte, congelada) = ResolveAccrualEnd(m, membresiasDelUsuario, ahoraColombia);

        m.AbonadoPeriodoAbiertoCOP += montoCOP;

        // La mensualidad también se acepta por el precio del plan: si la cuota valía menos (liquidación por
        // asistencias), lo que sobra queda abonado a la siguiente en lugar de perderse
        var mensualidad = tipoPago == TipoPago.MENSUALIDAD_TOTAL;
        var cubrioCuota = false;
        while (NextPeriodToPay(m, liquidacionesLista, corte, congelada) is { } cuota)
        {
            MoveTo(m, cuota.Hasta);
            if ((!mensualidad || cubrioCuota) && m.AbonadoPeriodoAbiertoCOP < cuota.ValorCOP)
                break;

            m.AbonadoPeriodoAbiertoCOP = Math.Max(0m, m.AbonadoPeriodoAbiertoCOP - cuota.ValorCOP);
            m.FechaFin = m.FechaFin.AddDays(PeriodDays(m));
            cubrioCuota = true;
        }

        // La cancelada o reemplazada no se reactiva aunque se pague su saldo; las demás se activan solo cuando pagan una
        // cuota y ya no deben otras vencidas. Mientras las deban el carnet sale inactivo, salvo autorización
        if (cubrioCuota && !congelada && ahoraColombia.Date <= PaymentDeadline(m.FechaFin))
            m.Estado = EstadoMembresia.ACTIVA;

        return true;
    }

    /// <summary>Avanza al periodo que se va a pagar, por encima de los que valen $0, sin cambiar la hora de FechaFin.</summary>
    private static void MoveTo(Membresia m, DateTime finPeriodo) =>
        m.FechaFin = m.FechaFin.AddDays((finPeriodo - m.FechaFin.Date).Days);
}
