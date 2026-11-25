using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Domain.Rules;

namespace Sportify.Tests.Domain;

/// <summary>Cobro por mes vencido: cuotas por pagar y vencidas, cancelación, reemplazo y efecto de los pagos aprobados.</summary>
public class MembershipDebtRulesTests
{
    private static readonly DateTime Hoy = new(2026, 11, 20, 10, 0, 0);

    /// <summary>Membresía cuyo primer periodo termina en <paramref name="fechaFin"/>.</summary>
    private static Membresia Membresia(int id, EstadoMembresia estado, DateTime fechaFin, int dias = 30, decimal precio = 100_000m) => new()
    {
        Id = id,
        UsuarioId = 4,
        Estado = estado,
        FechaInicio = fechaFin.AddDays(-dias),
        FechaFin = fechaFin,
        PlanMembresia = new PlanMembresia { Id = 1, Nombre = "Plan", PrecioCOP = precio, DuracionDias = dias }
    };

    private static Membresia Cancelada(DateTime fechaFin, DateTime cancelacion)
    {
        var m = Membresia(1, EstadoMembresia.SUSPENDIDA, fechaFin);
        m.FechaCancelacion = cancelacion;
        return m;
    }

    private static LiquidacionMensual Liquidacion(int anio, int mes, decimal monto, string tipo = "MITAD", int? membresiaId = null) => new()
    {
        UsuarioId = 4, MembresiaId = membresiaId, Anio = anio, Mes = mes, TipoLiquidacion = tipo, MontoLiquidadoCOP = monto
    };

    private static MembershipDebt Evaluate(Membresia m, DateTime ahora) =>
        MembershipDebtRules.Evaluate(m, [m], [], [], ahora);

    private static MembershipDebt Evaluate(Membresia m, DateTime ahora, params Membresia[] otras) =>
        MembershipDebtRules.Evaluate(m, [m, .. otras], [], [], ahora);

    private static MembershipDebt Evaluate(Membresia m, DateTime ahora, params LiquidacionMensual[] liquidaciones) =>
        MembershipDebtRules.Evaluate(m, [m], [], liquidaciones, ahora);

    // ─── Fecha límite de pago ───

    [Theory]
    [InlineData("2026-12-01", "2026-12-15")]
    [InlineData("2026-12-14", "2026-12-15")]
    [InlineData("2026-12-15", "2027-01-15")]
    [InlineData("2026-12-31", "2027-01-15")]
    [InlineData("2027-01-30", "2027-02-15")]
    public void PaymentDeadline_EsElDia15SiguienteAlFinDelPeriodo(string fin, string limite)
    {
        Assert.Equal(DateTime.Parse(limite), MembershipDebtRules.PaymentDeadline(DateTime.Parse(fin)));
    }

    [Theory]
    [InlineData("2026-11-01", "2026-11-15")]
    [InlineData("2026-11-15", "2026-11-15")]
    [InlineData("2026-11-16", "2026-12-15")]
    [InlineData("2026-12-31", "2027-01-15")]
    public void UpcomingPaymentDeadline_EsElProximoDia15(string hoy, string limite)
    {
        Assert.Equal(DateTime.Parse(limite), MembershipDebtRules.UpcomingPaymentDeadline(DateTime.Parse(hoy)));
    }

    // ─── Cuotas por pagar y vencidas ───

    [Fact]
    public void Evaluate_PeriodoEnCurso_NoDebeNada()
    {
        var deuda = Evaluate(Membresia(1, EstadoMembresia.ACTIVA, Hoy.Date.AddDays(3)), Hoy);

        Assert.Equal(0, deuda.CuotasPorPagar);
        Assert.Equal(0, deuda.CuotasVencidas);
        Assert.Equal(0m, deuda.PorPagarCOP);
        Assert.Equal(0m, deuda.DeudaCOP);
        Assert.Equal(100_000m, deuda.ValorCuotaCOP); // Se puede adelantar
        Assert.True(deuda.AdmitePagos);
        Assert.Equal(new DateTime(2026, 10, 24), deuda.PeriodoDesde);
        Assert.Equal(new DateTime(2026, 11, 23), deuda.PeriodoHasta);
        Assert.Equal(new DateTime(2026, 12, 15), deuda.FechaLimitePago);
    }

    [Theory]
    [InlineData("2027-01-31", 0, 0)] // Enero sigue en curso
    [InlineData("2027-02-01", 1, 0)]
    [InlineData("2027-02-15", 1, 0)]
    [InlineData("2027-02-16", 0, 1)]
    public void Evaluate_ElPagoDeEneroSeHaceEnFebrero(string hoy, int porPagar, int vencidas)
    {
        var enero = Membresia(1, EstadoMembresia.ACTIVA, new DateTime(2027, 1, 31));

        var deuda = Evaluate(enero, DateTime.Parse(hoy));

        Assert.Equal(porPagar, deuda.CuotasPorPagar);
        Assert.Equal(vencidas, deuda.CuotasVencidas);
        Assert.Equal(porPagar * 100_000m, deuda.PorPagarCOP);
        Assert.Equal(vencidas * 100_000m, deuda.DeudaCOP);
        Assert.Equal(new DateTime(2027, 1, 1), deuda.PeriodoDesde);
        Assert.Equal(new DateTime(2027, 1, 31), deuda.PeriodoHasta);
        Assert.Equal(new DateTime(2027, 2, 15), deuda.FechaLimitePago);
    }

    [Theory]
    [InlineData("2026-11-20", 0, 0)] // Termina hoy: sigue en curso
    [InlineData("2026-11-19", 1, 0)]
    [InlineData("2026-11-14", 0, 1)]
    [InlineData("2026-10-31", 0, 1)]
    [InlineData("2026-10-20", 1, 1)]
    [InlineData("2026-09-10", 0, 3)]
    public void Evaluate_CuentaLosPeriodosQueTerminaronSinPagarse(string fechaFin, int porPagar, int vencidas)
    {
        var deuda = Evaluate(Membresia(1, EstadoMembresia.ACTIVA, DateTime.Parse(fechaFin)), Hoy);

        Assert.Equal(porPagar, deuda.CuotasPorPagar);
        Assert.Equal(vencidas, deuda.CuotasVencidas);
        Assert.Equal(porPagar * 100_000m, deuda.PorPagarCOP);
        Assert.Equal(vencidas * 100_000m, deuda.DeudaCOP);
    }

    [Fact]
    public void Evaluate_MarcadaVencidaAMano_ExigeYaLaCuotaMasAntigua()
    {
        var porPagar = Evaluate(Membresia(1, EstadoMembresia.VENCIDA, new DateTime(2026, 11, 19)), Hoy);
        var enCurso = Evaluate(Membresia(1, EstadoMembresia.VENCIDA, new DateTime(2026, 11, 30)), Hoy);

        Assert.Equal((0, 1), (porPagar.CuotasPorPagar, porPagar.CuotasVencidas));
        Assert.Equal(100_000m, porPagar.DeudaCOP);
        Assert.Equal((0, 1), (enCurso.CuotasPorPagar, enCurso.CuotasVencidas));
    }

    [Fact]
    public void Evaluate_Pendiente_NoDebeAntesDeQueTermineElPeriodo()
    {
        var deuda = Evaluate(Membresia(1, EstadoMembresia.PENDIENTE, new DateTime(2026, 12, 10)), Hoy);

        Assert.Equal((0, 0), (deuda.CuotasPorPagar, deuda.CuotasVencidas));
    }

    [Fact]
    public void Evaluate_LosAbonosPorRevisarVanAparteYNoDescuentanDeLaCuota()
    {
        var m = Membresia(1, EstadoMembresia.ACTIVA, new DateTime(2026, 10, 11));
        m.AbonadoPeriodoAbiertoCOP = 30_000m;
        Pago[] pagos =
        [
            new() { Id = 1, MembresiaId = 1, TipoPago = TipoPago.ABONO_PARCIAL, MontoCOP = 20_000m, Estado = EstadoPago.PENDIENTE },
            new() { Id = 2, MembresiaId = 1, TipoPago = TipoPago.ABONO_PARCIAL, MontoCOP = 5_000m, Estado = EstadoPago.RECHAZADO },
            new() { Id = 3, MembresiaId = 1, TipoPago = TipoPago.ABONO_PARCIAL, MontoCOP = 7_000m, Estado = EstadoPago.PENDIENTE, EliminadoEn = Hoy }
        ];

        var deuda = MembershipDebtRules.Evaluate(m, [m], pagos, [], Hoy);

        Assert.Equal(2, deuda.CuotasVencidas);
        Assert.Equal(170_000m, deuda.DeudaCOP);
        Assert.Equal(20_000m, deuda.AbonosPendientesCOP);
        Assert.Equal(70_000m, deuda.SaldoCuotaCOP); // 100.000 - 30.000 aprobados
    }

    [Fact]
    public void Evaluate_CanceladaSinCuotas_NoTieneValorQuePagar()
    {
        var deuda = Evaluate(Cancelada(fechaFin: new DateTime(2026, 12, 10), cancelacion: new DateTime(2026, 11, 14)), Hoy);

        Assert.False(deuda.AdmitePagos);
        Assert.Equal(0m, deuda.ValorCuotaCOP);
        Assert.Equal(0m, deuda.SaldoCuotaCOP);
    }

    [Fact]
    public void Evaluate_AbonoALaCuotaPorPagar_DescuentaLoPorPagar()
    {
        var m = Membresia(1, EstadoMembresia.ACTIVA, new DateTime(2026, 11, 19));
        m.AbonadoPeriodoAbiertoCOP = 30_000m;

        var deuda = Evaluate(m, Hoy);

        Assert.Equal(70_000m, deuda.PorPagarCOP);
        Assert.Equal(0m, deuda.DeudaCOP);
    }

    [Fact]
    public void Evaluate_FechasSinAsignar_NoFalla()
    {
        var deuda = Evaluate(new Membresia { Id = 1, Estado = EstadoMembresia.ACTIVA }, Hoy);

        Assert.True(deuda.CuotasVencidas > 0);
    }

    // ─── Cancelación y reemplazo ───

    [Fact]
    public void Evaluate_Cancelada_CobraLosPeriodosQueTerminaronYNoCreceMas()
    {
        var m = Cancelada(fechaFin: new DateTime(2026, 9, 30), cancelacion: new DateTime(2026, 10, 20, 16, 30, 0));

        var enNoviembre = Evaluate(m, Hoy);
        var enMarzo = Evaluate(m, new DateTime(2027, 3, 1));

        Assert.Equal(1, enNoviembre.CuotasVencidas); // Septiembre; octubre quedó a medias
        Assert.Equal(1, enMarzo.CuotasVencidas);
        Assert.Equal(100_000m, enMarzo.DeudaCOP);
        Assert.True(enMarzo.MoraCongelada);
        Assert.True(enMarzo.AdmitePagos);
        Assert.Equal(new DateTime(2026, 10, 20), enMarzo.FechaCorteMora);
    }

    [Fact]
    public void Evaluate_CanceladaElUltimoDiaDelPeriodo_LoCobraCompleto()
    {
        var deuda = Evaluate(Cancelada(new DateTime(2026, 11, 18), new DateTime(2026, 11, 18)), Hoy);

        Assert.Equal(1, deuda.CuotasPorPagar);
        Assert.Equal(100_000m, deuda.PorPagarCOP);
    }

    [Fact]
    public void Evaluate_CanceladaSinFechaDeCancelacion_UsaSuUltimoCambio()
    {
        var m = Membresia(1, EstadoMembresia.SUSPENDIDA, new DateTime(2026, 9, 30));
        m.ActualizadoEn = new DateTime(2026, 11, 2);

        Assert.Equal(new DateTime(2026, 11, 2), Evaluate(m, Hoy).FechaCorteMora);
    }

    [Fact]
    public void Evaluate_CanceladaAMitadDePeriodo_NoCobraElPeriodoEnCurso()
    {
        var m = Cancelada(fechaFin: new DateTime(2026, 12, 1), cancelacion: new DateTime(2026, 11, 14));

        // Una liquidación corriente del mes no lo cobra: solo el caso especial
        var deuda = Evaluate(m, new DateTime(2026, 12, 20), Liquidacion(2026, 11, 50_000m));

        Assert.Equal((0, 0), (deuda.CuotasPorPagar, deuda.CuotasVencidas));
        Assert.True(deuda.MoraCongelada);
        Assert.False(deuda.AdmitePagos);
    }

    [Fact]
    public void Evaluate_AccidenteAMitadDeMes_CobraSoloLosDiasEntrenadosDeEseMes()
    {
        // Empezó el 1 de noviembre, se accidentó y canceló el 14. Entrenó 10 días: (120.000 / 30) × 10
        var m = Cancelada(fechaFin: new DateTime(2026, 12, 1), cancelacion: new DateTime(2026, 11, 14));
        var diasEntrenados = Liquidacion(2026, 11, 40_000m, "CASO_ESPECIAL", membresiaId: 1);

        var enNoviembre = Evaluate(m, Hoy, diasEntrenados);
        Assert.Equal((1, 0), (enNoviembre.CuotasPorPagar, enNoviembre.CuotasVencidas));
        Assert.Equal(40_000m, enNoviembre.PorPagarCOP);
        Assert.Equal(40_000m, enNoviembre.ValorCuotaCOP);
        Assert.Equal(new DateTime(2026, 11, 1), enNoviembre.PeriodoDesde);
        Assert.Equal(new DateTime(2026, 12, 15), enNoviembre.FechaLimitePago);
        Assert.True(enNoviembre.AdmitePagos);

        var enEnero = Evaluate(m, new DateTime(2027, 1, 20), diasEntrenados);
        Assert.Equal((0, 1), (enEnero.CuotasPorPagar, enEnero.CuotasVencidas));
        Assert.Equal(40_000m, enEnero.DeudaCOP);

        MembershipDebtRules.ApplyApprovedPayment(m, TipoPago.MENSUALIDAD_TOTAL, 40_000m, [diasEntrenados], [m], Hoy);
        Assert.Equal(EstadoMembresia.SUSPENDIDA, m.Estado);
        Assert.Equal(0m, m.AbonadoPeriodoAbiertoCOP);
        Assert.False(Evaluate(m, Hoy, diasEntrenados).AdmitePagos);
    }

    [Fact]
    public void Evaluate_AccidenteConUnPeriodoAnteriorSinPagar_SumaLosDos()
    {
        var m = Cancelada(fechaFin: new DateTime(2026, 10, 31), cancelacion: new DateTime(2026, 11, 14));

        var deuda = Evaluate(m, Hoy, Liquidacion(2026, 11, 40_000m, "CASO_ESPECIAL"));

        Assert.Equal(1, deuda.CuotasVencidas); // Octubre: se pagaba hasta el 15 de noviembre
        Assert.Equal(100_000m, deuda.DeudaCOP);
        Assert.Equal(1, deuda.CuotasPorPagar); // Los días entrenados de noviembre
        Assert.Equal(40_000m, deuda.PorPagarCOP);
        Assert.Equal(100_000m, deuda.ValorCuotaCOP); // Primero la más antigua
    }

    [Fact]
    public void Evaluate_CasoEspecialDelMesQueYaPagoLaCuotaAnterior_NoSeCobraDosVeces()
    {
        // Empezó el 20 de septiembre: la primera cuota (hasta el 20 de octubre) es la de octubre y ya está pagada
        var m = Cancelada(fechaFin: new DateTime(2026, 11, 19), cancelacion: new DateTime(2026, 11, 10));
        m.FechaInicio = new DateTime(2026, 9, 20);

        var deuda = Evaluate(m, Hoy,
            Liquidacion(2026, 10, 30_000m, "CASO_ESPECIAL"),
            Liquidacion(2026, 11, 20_000m, "CASO_ESPECIAL"),
            Liquidacion(2026, 12, 15_000m, "CASO_ESPECIAL"),
            Liquidacion(2026, 11, 90_000m, "CASO_ESPECIAL", membresiaId: 99));

        Assert.Equal(1, deuda.CuotasPorPagar);
        Assert.Equal(20_000m, deuda.PorPagarCOP);
    }

    [Fact]
    public void Evaluate_CanceladaConElPeriodoPagadoPorAdelantado_NoDebeNada()
    {
        // El periodo en curso (hasta el 1 de diciembre) ya se pagó: el siguiente no ha empezado
        var m = Cancelada(fechaFin: new DateTime(2026, 12, 31), cancelacion: new DateTime(2026, 11, 14));
        m.FechaInicio = new DateTime(2026, 11, 1);

        Assert.False(Evaluate(m, Hoy, Liquidacion(2026, 11, 40_000m, "CASO_ESPECIAL")).AdmitePagos);
    }

    [Fact]
    public void Evaluate_ReemplazadaPorOtraMembresia_CongelaLaDeudaAlInicioDeLaNueva()
    {
        var vieja = Membresia(1, EstadoMembresia.VENCIDA, new DateTime(2026, 8, 31));
        var nueva = Membresia(2, EstadoMembresia.ACTIVA, new DateTime(2026, 11, 14));
        nueva.FechaInicio = new DateTime(2026, 10, 15);

        var deuda = Evaluate(vieja, Hoy, nueva);

        Assert.Equal(2, deuda.CuotasVencidas); // Agosto y septiembre; la nueva empezó el 15 de octubre
        Assert.True(deuda.MoraCongelada);
        Assert.Equal(new DateTime(2026, 10, 15), deuda.FechaCorteMora);
    }

    // ─── Valor de la cuota ───

    [Fact]
    public void PeriodObligation_UsaElMesQueOcupaLaMayorParteDelPeriodoSinRepetirlo()
    {
        var m = Membresia(1, EstadoMembresia.ACTIVA, new DateTime(2026, 9, 30));
        List<LiquidacionMensual> liquidaciones =
        [
            Liquidacion(2026, 10, 50_000m),
            Liquidacion(2027, 1, 40_000m),
            Liquidacion(2026, 11, 1_000m, membresiaId: 99)
        ];

        // Del 1 de octubre: octubre. Del 31 de octubre: noviembre (la liquidación de otra membresía no cuenta)
        Assert.Equal(50_000m, MembershipDebtRules.PeriodObligation(m, liquidaciones, new DateTime(2026, 10, 1)));
        Assert.Equal(100_000m, MembershipDebtRules.PeriodObligation(m, liquidaciones, new DateTime(2026, 10, 31)));

        // Del 17 de diciembre y del 16 de enero: ambas tienen la mitad en enero, que solo se cobra a la primera
        Assert.Equal(40_000m, MembershipDebtRules.PeriodObligation(m, liquidaciones, new DateTime(2026, 12, 17)));
        Assert.Equal(100_000m, MembershipDebtRules.PeriodObligation(m, liquidaciones, new DateTime(2027, 1, 16)));
    }

    [Fact]
    public void Evaluate_PrimerPeriodo_UsaLaLiquidacionDeSuMes()
    {
        // La mitad del primer periodo cae el 31 de enero, y la de un periodo anterior habría caído el 1 de enero
        var m = Membresia(1, EstadoMembresia.ACTIVA, new DateTime(2027, 2, 14));

        Assert.Equal(40_000m, Evaluate(m, new DateTime(2027, 2, 15), Liquidacion(2027, 1, 40_000m)).ValorCuotaCOP);
    }

    // Octubre liquidado en $0 (caso especial sin asistencias) y noviembre a mitad de precio
    private static readonly LiquidacionMensual[] OctubreSinCobro = [Liquidacion(2026, 10, 0m), Liquidacion(2026, 11, 50_000m)];

    [Fact]
    public void Evaluate_MesLiquidadoEnCero_NoCuentaComoCuota()
    {
        var m = Membresia(1, EstadoMembresia.ACTIVA, new DateTime(2026, 10, 31));

        var enNoviembre = Evaluate(m, Hoy, OctubreSinCobro);
        Assert.Equal((0, 0), (enNoviembre.CuotasPorPagar, enNoviembre.CuotasVencidas));
        Assert.Equal(50_000m, enNoviembre.ValorCuotaCOP); // La próxima es la de noviembre
        Assert.Equal(new DateTime(2026, 11, 1), enNoviembre.PeriodoDesde);
        Assert.Equal(new DateTime(2026, 11, 30), enNoviembre.PeriodoHasta);

        Assert.Equal(50_000m, Evaluate(m, new DateTime(2026, 12, 5), OctubreSinCobro).PorPagarCOP);
        Assert.Equal(50_000m, Evaluate(m, new DateTime(2026, 12, 16), OctubreSinCobro).DeudaCOP);
    }

    // Caso especial de noviembre con 7 días asistidos: (50.000 / 30) × 7 = 11.666,67
    private static readonly LiquidacionMensual NoviembreConCentavos = Liquidacion(2026, 11, 11_666.67m, "CASO_ESPECIAL");

    [Fact]
    public void Evaluate_LiquidacionConCentavos_CobraLaCuotaEnPesosEnteros()
    {
        var m = Membresia(1, EstadoMembresia.ACTIVA, new DateTime(2026, 11, 30));

        var deuda = Evaluate(m, new DateTime(2026, 12, 16), NoviembreConCentavos);

        // El panel muestra $ 11.667: ese es el monto que se puede pagar y el que el servidor acepta
        Assert.Equal(1, deuda.CuotasVencidas);
        Assert.Equal(11_667m, deuda.ValorCuotaCOP);
        Assert.Equal(11_667m, deuda.DeudaCOP);
        Assert.Equal(11_667m, deuda.SaldoCuotaCOP);
    }

    // ─── Pagos aprobados ───

    [Fact]
    public void ApplyApprovedPayment_PrimerPago_CubreUnSoloPeriodo()
    {
        // Asignada el 1 de noviembre y pagada en diciembre: queda debiendo desde diciembre, que se paga en enero
        var m = Membresia(1, EstadoMembresia.ACTIVA, new DateTime(2026, 12, 1));

        MembershipDebtRules.ApplyApprovedPayment(m, TipoPago.MENSUALIDAD_TOTAL, 100_000m, [], [m], new DateTime(2026, 12, 10));

        Assert.Equal(new DateTime(2026, 12, 31), m.FechaFin);
        Assert.Equal((0, 0), (Evaluate(m, new DateTime(2026, 12, 31)).CuotasPorPagar, Evaluate(m, new DateTime(2026, 12, 31)).CuotasVencidas));
        var enEnero = Evaluate(m, new DateTime(2027, 1, 5));
        Assert.Equal(1, enEnero.CuotasPorPagar);
        Assert.Equal(new DateTime(2026, 12, 2), enEnero.PeriodoDesde);
        Assert.Equal(new DateTime(2027, 1, 15), enEnero.FechaLimitePago);
    }

    [Fact]
    public void ApplyApprovedPayment_MensualidadCubreLaCuotaMasAntigua()
    {
        // Terminaron sin pagarse los periodos del 20 ago, 19 sep y 19 oct (vencidos) y el del 18 nov (por pagar)
        var m = Membresia(1, EstadoMembresia.VENCIDA, new DateTime(2026, 8, 20));
        var antes = Evaluate(m, Hoy);
        Assert.Equal((1, 3), (antes.CuotasPorPagar, antes.CuotasVencidas));

        var efecto = MembershipDebtRules.ApplyApprovedPayment(m, TipoPago.MENSUALIDAD_TOTAL, 100_000m, [], [m], Hoy);

        Assert.True(efecto.MembresiaCambio);
        Assert.Equal(0m, efecto.SaldoFavorCOP);
        Assert.Equal(new DateTime(2026, 8, 20), efecto.CuotaCubierta!.Hasta);
        Assert.Equal(new DateTime(2026, 9, 19), m.FechaFin);
        Assert.Equal(EstadoMembresia.VENCIDA, m.Estado);
        var despues = Evaluate(m, Hoy);
        Assert.Equal((1, 2), (despues.CuotasPorPagar, despues.CuotasVencidas));
    }

    [Fact]
    public void ApplyApprovedPayment_LoQueSobraDeLosAbonosEsSaldoAFavor()
    {
        // Dos abonos enviados a la vez sobre la misma cuota: al aprobar el segundo se pasan del valor
        var m = Membresia(1, EstadoMembresia.ACTIVA, Hoy.Date.AddDays(-10));

        var primero = MembershipDebtRules.ApplyApprovedPayment(m, TipoPago.ABONO_PARCIAL, 80_000m, [], [m], Hoy);
        Assert.Equal((true, 0m), (primero.MembresiaCambio, primero.SaldoFavorCOP));
        Assert.Null(primero.CuotaCubierta);
        Assert.Equal(80_000m, m.AbonadoPeriodoAbiertoCOP);

        var segundo = MembershipDebtRules.ApplyApprovedPayment(m, TipoPago.ABONO_PARCIAL, 70_000m, [], [m], Hoy);
        Assert.Equal(50_000m, segundo.SaldoFavorCOP);
        Assert.Equal(Hoy.Date.AddDays(-10), segundo.CuotaCubierta!.Hasta);

        // No pasa a la cuota siguiente
        Assert.Equal(Hoy.Date.AddDays(20), m.FechaFin);
        Assert.Equal(0m, m.AbonadoPeriodoAbiertoCOP);
        Assert.Equal(EstadoMembresia.ACTIVA, m.Estado);
    }

    [Fact]
    public void ApplyApprovedPayment_MensualidadSobreUnaCuotaConAbonos_DejaLosAbonosComoSaldoAFavor()
    {
        var m = Membresia(1, EstadoMembresia.ACTIVA, Hoy.Date.AddDays(-10));
        m.AbonadoPeriodoAbiertoCOP = 30_000m;

        var efecto = MembershipDebtRules.ApplyApprovedPayment(m, TipoPago.MENSUALIDAD_TOTAL, 100_000m, [], [m], Hoy);

        Assert.Equal(30_000m, efecto.SaldoFavorCOP);
        Assert.Equal(0m, m.AbonadoPeriodoAbiertoCOP);
        Assert.Equal(Hoy.Date.AddDays(20), m.FechaFin);
    }

    [Fact]
    public void ApplyApprovedPayment_MensualidadQueYaNoAlcanza_QuedaComoAbono()
    {
        // Se envió por los 50.000 de octubre, pero otro pago cubrió octubre primero: la cuota más antigua vale 100.000
        var m = Membresia(1, EstadoMembresia.ACTIVA, new DateTime(2026, 11, 30));

        var efecto = MembershipDebtRules.ApplyApprovedPayment(
            m, TipoPago.MENSUALIDAD_TOTAL, 50_000m, [Liquidacion(2026, 10, 50_000m)], [m], new DateTime(2026, 12, 5));

        Assert.Equal((true, 0m), (efecto.MembresiaCambio, efecto.SaldoFavorCOP));
        Assert.Equal(new DateTime(2026, 11, 30), m.FechaFin);
        Assert.Equal(50_000m, m.AbonadoPeriodoAbiertoCOP);
    }

    [Fact]
    public void ApplyApprovedPayment_MembresiaCanceladaQueYaNoDebeNada_TodoEsSaldoAFavor()
    {
        var m = Cancelada(fechaFin: new DateTime(2026, 12, 10), cancelacion: new DateTime(2026, 11, 14));

        var efecto = MembershipDebtRules.ApplyApprovedPayment(m, TipoPago.MENSUALIDAD_TOTAL, 100_000m, [], [m], Hoy);

        Assert.Equal(new PaymentEffect(false, 100_000m, null), efecto);
        Assert.Equal(new DateTime(2026, 12, 10), m.FechaFin);
        Assert.Equal(0m, m.AbonadoPeriodoAbiertoCOP);
    }

    [Fact]
    public void ApplyApprovedPayment_PonerseAlDia_ActivaLaMembresia()
    {
        var m = Membresia(1, EstadoMembresia.VENCIDA, new DateTime(2026, 10, 31));

        MembershipDebtRules.ApplyApprovedPayment(m, TipoPago.MENSUALIDAD_TOTAL, 100_000m, [], [m], Hoy);

        Assert.Equal(EstadoMembresia.ACTIVA, m.Estado);
    }

    [Fact]
    public void ApplyApprovedPayment_AbonoQueNoCubreLaCuota_NoLaActiva()
    {
        var m = Membresia(1, EstadoMembresia.VENCIDA, new DateTime(2026, 11, 30));

        MembershipDebtRules.ApplyApprovedPayment(m, TipoPago.ABONO_PARCIAL, 40_000m, [], [m], Hoy);

        Assert.Equal(EstadoMembresia.VENCIDA, m.Estado);
        Assert.Equal(40_000m, m.AbonadoPeriodoAbiertoCOP);
    }

    [Fact]
    public void ApplyApprovedPayment_SaldoDeMembresiaCancelada_NoLaReactiva()
    {
        var m = Cancelada(fechaFin: new DateTime(2026, 10, 31), cancelacion: new DateTime(2026, 11, 10));

        MembershipDebtRules.ApplyApprovedPayment(m, TipoPago.MENSUALIDAD_TOTAL, 100_000m, [], [m], Hoy);

        Assert.Equal(new DateTime(2026, 11, 30), m.FechaFin);
        Assert.Equal(EstadoMembresia.SUSPENDIDA, m.Estado);
        Assert.False(Evaluate(m, Hoy).AdmitePagos);
    }

    [Fact]
    public void ApplyApprovedPayment_SaldoDeMembresiaReemplazada_NoLaReactiva()
    {
        var vieja = Membresia(1, EstadoMembresia.VENCIDA, new DateTime(2026, 10, 31));
        var nueva = Membresia(2, EstadoMembresia.ACTIVA, new DateTime(2026, 12, 15));

        MembershipDebtRules.ApplyApprovedPayment(vieja, TipoPago.MENSUALIDAD_TOTAL, 100_000m, [], [vieja, nueva], Hoy);

        Assert.Equal(EstadoMembresia.VENCIDA, vieja.Estado);
        Assert.Equal(0, Evaluate(vieja, Hoy, nueva).CuotasVencidas);
    }

    [Fact]
    public void ApplyApprovedPayment_SaltaLaCuotaLiquidadaEnCero()
    {
        var m = Membresia(1, EstadoMembresia.ACTIVA, new DateTime(2026, 10, 31, 18, 0, 0));

        MembershipDebtRules.ApplyApprovedPayment(
            m, TipoPago.MENSUALIDAD_TOTAL, 50_000m, OctubreSinCobro, [m], new DateTime(2026, 12, 5));

        // Octubre no se cobra y la mensualidad cubre noviembre (la hora se conserva)
        Assert.Equal(new DateTime(2026, 12, 30, 18, 0, 0), m.FechaFin);
        Assert.Equal(0m, m.AbonadoPeriodoAbiertoCOP);
        Assert.Equal(EstadoMembresia.ACTIVA, m.Estado);
    }

    [Fact]
    public void ApplyApprovedPayment_MensualidadPorElPrecioDelPlanSobreUnaCuotaMenor_DejaSaldoAFavor()
    {
        // La cuota de noviembre vale su liquidación (50.000) y se paga por el precio del plan
        var m = Membresia(1, EstadoMembresia.ACTIVA, new DateTime(2026, 11, 30));

        var efecto = MembershipDebtRules.ApplyApprovedPayment(
            m, TipoPago.MENSUALIDAD_TOTAL, 100_000m, OctubreSinCobro, [m], new DateTime(2026, 12, 5));

        Assert.Equal(50_000m, efecto.SaldoFavorCOP);
        Assert.Equal(new DateTime(2026, 12, 30), m.FechaFin);
        Assert.Equal(0m, m.AbonadoPeriodoAbiertoCOP);
        Assert.Equal(EstadoMembresia.ACTIVA, m.Estado);
    }

    [Fact]
    public void ApplyApprovedPayment_MensualidadPorLaCuotaRedondeada_LaCubreSinDejarCentavos()
    {
        var m = Membresia(1, EstadoMembresia.ACTIVA, new DateTime(2026, 11, 30));

        MembershipDebtRules.ApplyApprovedPayment(
            m, TipoPago.MENSUALIDAD_TOTAL, 11_667m, [NoviembreConCentavos], [m], new DateTime(2026, 12, 5));

        Assert.Equal(new DateTime(2026, 12, 30), m.FechaFin);
        Assert.Equal(0m, m.AbonadoPeriodoAbiertoCOP);
    }

    [Theory]
    [InlineData(TipoPago.COMPETENCIA)]
    [InlineData(TipoPago.OTRO)]
    public void ApplyApprovedPayment_CompetenciaYOtro_NoTocanLaMembresia(TipoPago tipo)
    {
        var m = Membresia(1, EstadoMembresia.VENCIDA, Hoy.Date.AddDays(-10));
        var finAntes = m.FechaFin;

        Assert.Equal(default, MembershipDebtRules.ApplyApprovedPayment(m, tipo, 100_000m, [], [m], Hoy));
        Assert.Equal(finAntes, m.FechaFin);
        Assert.Equal(0m, m.AbonadoPeriodoAbiertoCOP);
    }

    // ─── Abonos cuando cambia la cuota o la membresía deja de seguir ───

    [Theory]
    [InlineData(40_000, 0, false)]      // No alcanza: sigue abonado
    [InlineData(50_000, 0, true)]       // Justo
    [InlineData(80_000, 30_000, true)]  // Sobra
    public void SettleAdvances_SeLiquidoElMesPorMenos_CubreLaCuotaYLoQueSobraEsSaldoAFavor(
        decimal abonado, decimal saldoFavor, bool cubierta)
    {
        // Abonó a noviembre antes de que se liquidara por medio mes (50.000)
        var m = Membresia(1, EstadoMembresia.ACTIVA, new DateTime(2026, 11, 30));
        m.AbonadoPeriodoAbiertoCOP = abonado;
        var enDiciembre = new DateTime(2026, 12, 5);
        var noviembre = Liquidacion(2026, 11, 50_000m);

        var efecto = MembershipDebtRules.SettleAdvances(m, [noviembre], [m], enDiciembre);

        Assert.Equal((cubierta, saldoFavor), (efecto.MembresiaCambio, efecto.SaldoFavorCOP));
        Assert.Equal(cubierta, efecto.CuotaCubierta is not null);
        Assert.Equal(cubierta ? 0m : abonado, m.AbonadoPeriodoAbiertoCOP);
        Assert.Equal(new DateTime(2026, cubierta ? 12 : 11, 30), m.FechaFin);
        Assert.Equal(cubierta ? 0 : 1, Evaluate(m, enDiciembre, noviembre).CuotasPorPagar);
    }

    [Fact]
    public void SettleAdvances_CanceladaSinCuotas_DejaLosAbonosComoSaldoAFavor()
    {
        var m = Cancelada(fechaFin: new DateTime(2026, 12, 10), cancelacion: new DateTime(2026, 11, 14));
        m.AbonadoPeriodoAbiertoCOP = 45_000m;

        Assert.Equal(new PaymentEffect(true, 45_000m, null), MembershipDebtRules.SettleAdvances(m, [], [m], Hoy));
        Assert.Equal(0m, m.AbonadoPeriodoAbiertoCOP);
    }

    [Fact]
    public void SettleAdvances_CanceladaConCuotas_LosAbonosSiguenEnLaCuota()
    {
        var m = Cancelada(fechaFin: new DateTime(2026, 10, 31), cancelacion: new DateTime(2026, 11, 14));
        m.AbonadoPeriodoAbiertoCOP = 45_000m;

        Assert.Equal(default, MembershipDebtRules.SettleAdvances(m, [], [m], Hoy));
        Assert.Equal(45_000m, m.AbonadoPeriodoAbiertoCOP);
    }

    [Fact]
    public void SettleAdvances_AccidenteConAbonos_DescuentaLosDiasEntrenados()
    {
        var m = Cancelada(fechaFin: new DateTime(2026, 12, 1), cancelacion: new DateTime(2026, 11, 14));
        m.AbonadoPeriodoAbiertoCOP = 60_000m;
        var diasEntrenados = Liquidacion(2026, 11, 40_000m, "CASO_ESPECIAL", membresiaId: 1);

        var efecto = MembershipDebtRules.SettleAdvances(m, [diasEntrenados], [m], Hoy);

        Assert.Equal(20_000m, efecto.SaldoFavorCOP);
        Assert.Equal(EstadoMembresia.SUSPENDIDA, m.Estado);
        Assert.False(Evaluate(m, Hoy, diasEntrenados).AdmitePagos);
    }

    [Fact]
    public void SettleAdvances_SinAbonos_NoCambiaNada()
    {
        var m = Cancelada(fechaFin: new DateTime(2026, 12, 10), cancelacion: new DateTime(2026, 11, 14));

        Assert.Equal(default, MembershipDebtRules.SettleAdvances(m, [], [m], Hoy));
    }

    // ─── Carnet y liquidación de asistencias ───

    [Theory]
    [InlineData(EstadoMembresia.ACTIVA, "2026-11-30", true)]   // En curso
    [InlineData(EstadoMembresia.ACTIVA, "2026-11-19", true)]   // Terminó y se paga hasta el 15 de diciembre
    [InlineData(EstadoMembresia.ACTIVA, "2026-11-14", false)]  // Se pagaba hasta el 15 de noviembre
    [InlineData(EstadoMembresia.VENCIDA, "2026-11-30", false)]
    [InlineData(EstadoMembresia.SUSPENDIDA, "2026-11-30", false)]
    [InlineData(EstadoMembresia.PENDIENTE, "2026-11-30", false)]
    public void IsInGoodStanding_ActivaYSinCuotasVencidas(EstadoMembresia estado, string fechaFin, bool esperado)
    {
        var m = Membresia(1, estado, DateTime.Parse(fechaFin));

        Assert.Equal(esperado, MembershipDebtRules.IsInGoodStanding(m, [m], [], Hoy));
    }

    [Fact]
    public void IsInGoodStanding_MesEnCero_SigueAlDia()
    {
        var m = Membresia(1, EstadoMembresia.ACTIVA, new DateTime(2026, 10, 31));

        Assert.False(MembershipDebtRules.IsInGoodStanding(m, [m], [], Hoy));
        Assert.True(MembershipDebtRules.IsInGoodStanding(m, [m], OctubreSinCobro, Hoy));
    }

    [Fact]
    public void IsInGoodStanding_Reemplazada_NoCuenta()
    {
        var vieja = Membresia(1, EstadoMembresia.ACTIVA, new DateTime(2026, 11, 30));
        var nueva = Membresia(2, EstadoMembresia.VENCIDA, new DateTime(2026, 11, 30));

        Assert.False(MembershipDebtRules.IsInGoodStanding(vieja, [vieja, nueva], [], Hoy));
    }

    [Fact]
    public void ResolveMembershipForMonth_ElMesDelAccidenteEsDeLaCanceladaYElSiguienteDeLaNueva()
    {
        var cancelada = Cancelada(fechaFin: new DateTime(2027, 5, 1), cancelacion: new DateTime(2026, 10, 14));
        cancelada.FechaInicio = new DateTime(2026, 9, 1);
        var nueva = Membresia(2, EstadoMembresia.ACTIVA, new DateTime(2026, 12, 5)); // Desde el 5 de noviembre

        Assert.Same(cancelada, MembershipDebtRules.ResolveMembershipForMonth([nueva, cancelada], 2026, 10));
        Assert.Same(nueva, MembershipDebtRules.ResolveMembershipForMonth([nueva, cancelada], 2026, 11));
        Assert.Same(nueva, MembershipDebtRules.ResolveMembershipForMonth([nueva, cancelada], 2025, 1)); // Ninguna: la última
        Assert.Null(MembershipDebtRules.ResolveMembershipForMonth([], 2026, 11));
    }

    [Fact]
    public void ResolveMembershipForMonth_VuelveElMismoMes_ElCasoEspecialEsDeLaCancelada()
    {
        var cancelada = Cancelada(fechaFin: new DateTime(2026, 11, 20), cancelacion: new DateTime(2026, 11, 3));
        var nueva = Membresia(2, EstadoMembresia.ACTIVA, new DateTime(2026, 12, 10)); // Desde el 10 de noviembre

        Assert.Same(nueva, MembershipDebtRules.ResolveMembershipForMonth([cancelada, nueva], 2026, 11));
        Assert.Same(cancelada, MembershipDebtRules.ResolveMembershipForMonth([cancelada, nueva], 2026, 11, casoEspecial: true));
    }
}
