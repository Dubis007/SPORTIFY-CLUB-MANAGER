using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Domain.Rules;

namespace Sportify.Tests.Domain;

/// <summary>Mora de una membresía: cuotas vencidas, cancelación, reemplazo y efecto de los pagos aprobados.</summary>
public class MembershipDebtRulesTests
{
    private static readonly DateTime Hoy = new(2026, 11, 20, 10, 0, 0);

    private static Membresia Membresia(int id, EstadoMembresia estado, DateTime fechaFin, int dias = 30, decimal precio = 100_000m) => new()
    {
        Id = id,
        UsuarioId = 4,
        Estado = estado,
        FechaInicio = fechaFin.AddDays(-dias),
        FechaFin = fechaFin,
        PlanMembresia = new PlanMembresia { Id = 1, Nombre = "Plan", PrecioCOP = precio, DuracionDias = dias }
    };

    private static MembershipDebt Evaluate(Membresia m, DateTime ahora, params Membresia[] otras) =>
        MembershipDebtRules.Evaluate(m, [m, .. otras], [], [], ahora);

    [Fact]
    public void Evaluate_AlDia_NoDebeNada()
    {
        var deuda = Evaluate(Membresia(1, EstadoMembresia.ACTIVA, Hoy.AddDays(3)), Hoy);

        Assert.Equal(0, deuda.CuotasVencidas);
        Assert.Equal(0m, deuda.DeudaCOP);
        Assert.Equal(100_000m, deuda.ValorCuotaCOP);
        Assert.True(deuda.AdmitePagos);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(30, 1)]
    [InlineData(31, 2)]
    [InlineData(61, 3)]
    public void Evaluate_CuentaUnaCuotaPorCadaPeriodoQueEmpezoSinPagarse(int diasDesdeElCorte, int cuotas)
    {
        var deuda = Evaluate(Membresia(1, EstadoMembresia.ACTIVA, Hoy.Date.AddDays(-diasDesdeElCorte)), Hoy);

        Assert.Equal(cuotas, deuda.CuotasVencidas);
        Assert.Equal(cuotas * 100_000m, deuda.DeudaCOP);
    }

    [Fact]
    public void Evaluate_Cancelada_LaMoraNoCreceDespuesDeLaCancelacion()
    {
        var m = Membresia(1, EstadoMembresia.SUSPENDIDA, new DateTime(2026, 9, 30));
        m.FechaCancelacion = new DateTime(2026, 10, 20, 16, 30, 0);

        var enNoviembre = Evaluate(m, Hoy);
        var enMarzo = Evaluate(m, new DateTime(2027, 3, 1));

        Assert.Equal(1, enNoviembre.CuotasVencidas);
        Assert.Equal(1, enMarzo.CuotasVencidas);
        Assert.Equal(100_000m, enMarzo.DeudaCOP);
        Assert.True(enMarzo.MoraCongelada);
        Assert.True(enMarzo.AdmitePagos);
        Assert.Equal(new DateTime(2026, 10, 20), enMarzo.FechaCorteMora);
    }

    [Fact]
    public void Evaluate_CanceladaSinFechaDeCancelacion_UsaSuUltimoCambio()
    {
        var m = Membresia(1, EstadoMembresia.SUSPENDIDA, new DateTime(2026, 9, 30));
        m.ActualizadoEn = new DateTime(2026, 11, 2);

        Assert.Equal(new DateTime(2026, 11, 2), Evaluate(m, Hoy).FechaCorteMora);
    }

    [Fact]
    public void Evaluate_CanceladaAlDia_NoAdmitePagos()
    {
        var m = Membresia(1, EstadoMembresia.SUSPENDIDA, new DateTime(2026, 12, 10));
        m.FechaCancelacion = new DateTime(2026, 11, 10);

        var deuda = Evaluate(m, Hoy);

        Assert.Equal(0, deuda.CuotasVencidas);
        Assert.True(deuda.MoraCongelada);
        Assert.False(deuda.AdmitePagos);
    }

    [Fact]
    public void Evaluate_ReemplazadaPorOtraMembresia_CongelaLaMoraAlInicioDeLaNueva()
    {
        var vieja = Membresia(1, EstadoMembresia.VENCIDA, new DateTime(2026, 8, 31));
        var nueva = Membresia(2, EstadoMembresia.ACTIVA, new DateTime(2026, 11, 14));
        nueva.FechaInicio = new DateTime(2026, 10, 15);

        var deuda = Evaluate(vieja, Hoy, nueva);

        Assert.Equal(2, deuda.CuotasVencidas); // Desde el 1 de septiembre y el 1 de octubre; la nueva empezó el 15
        Assert.True(deuda.MoraCongelada);
        Assert.Equal(new DateTime(2026, 10, 15), deuda.FechaCorteMora);
    }

    [Fact]
    public void Evaluate_PendientePasadoElDia15_DebeLaCuotaDelMes()
    {
        var m = Membresia(1, EstadoMembresia.PENDIENTE, new DateTime(2026, 12, 10));

        Assert.Equal(1, Evaluate(m, Hoy).CuotasVencidas);
        Assert.Equal(0, Evaluate(m, new DateTime(2026, 11, 10)).CuotasVencidas);
    }

    [Fact]
    public void Evaluate_DescuentaLoAbonadoYLosAbonosEnRevisionDelSaldoDeLaCuota()
    {
        var m = Membresia(1, EstadoMembresia.ACTIVA, Hoy.Date.AddDays(-40));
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
        Assert.Equal(50_000m, deuda.SaldoCuotaCOP);
    }

    [Fact]
    public void PeriodObligation_UsaElMesQueOcupaLaMayorParteDelPeriodoSinRepetirlo()
    {
        var m = Membresia(1, EstadoMembresia.ACTIVA, new DateTime(2026, 9, 30));
        List<LiquidacionMensual> liquidaciones =
        [
            new() { UsuarioId = 4, Anio = 2026, Mes = 10, MontoLiquidadoCOP = 50_000m },
            new() { UsuarioId = 4, Anio = 2027, Mes = 1, MontoLiquidadoCOP = 40_000m },
            new() { UsuarioId = 4, MembresiaId = 99, Anio = 2026, Mes = 11, MontoLiquidadoCOP = 1_000m }
        ];

        // Del 1 de octubre: octubre. Del 31 de octubre: noviembre (la liquidación de otra membresía no cuenta)
        Assert.Equal(50_000m, MembershipDebtRules.PeriodObligation(m, liquidaciones, new DateTime(2026, 10, 1)));
        Assert.Equal(100_000m, MembershipDebtRules.PeriodObligation(m, liquidaciones, new DateTime(2026, 10, 31)));

        // Del 17 de diciembre y del 16 de enero: ambas tienen la mitad en enero, que solo se cobra a la primera
        Assert.Equal(40_000m, MembershipDebtRules.PeriodObligation(m, liquidaciones, new DateTime(2026, 12, 17)));
        Assert.Equal(100_000m, MembershipDebtRules.PeriodObligation(m, liquidaciones, new DateTime(2027, 1, 16)));
    }

    [Fact]
    public void ApplyApprovedPayment_MensualidadCubreLaCuotaMasAntigua()
    {
        // Paga hasta el 20 de agosto: al 20 de noviembre debe cuatro cuotas (21 ago, 20 sep, 20 oct y 19 nov)
        var m = Membresia(1, EstadoMembresia.VENCIDA, new DateTime(2026, 8, 20));
        Assert.Equal(4, Evaluate(m, Hoy).CuotasVencidas);

        Assert.True(MembershipDebtRules.ApplyApprovedPayment(m, TipoPago.MENSUALIDAD_TOTAL, 100_000m, [], [m], Hoy));

        Assert.Equal(new DateTime(2026, 9, 19), m.FechaFin);
        Assert.Equal(EstadoMembresia.VENCIDA, m.Estado);
        Assert.Equal(3, Evaluate(m, Hoy).CuotasVencidas);
    }

    [Fact]
    public void ApplyApprovedPayment_AbonoQueSobraSigueConLaCuotaSiguiente()
    {
        var m = Membresia(1, EstadoMembresia.ACTIVA, Hoy.Date.AddDays(-10));

        MembershipDebtRules.ApplyApprovedPayment(m, TipoPago.ABONO_PARCIAL, 150_000m, [], [m], Hoy);

        Assert.Equal(Hoy.Date.AddDays(20), m.FechaFin);
        Assert.Equal(50_000m, m.AbonadoPeriodoAbiertoCOP);
        Assert.Equal(EstadoMembresia.ACTIVA, m.Estado);
    }

    [Fact]
    public void ApplyApprovedPayment_PonerseAlDia_ActivaLaMembresia()
    {
        var m = Membresia(1, EstadoMembresia.VENCIDA, Hoy.Date.AddDays(-5));

        MembershipDebtRules.ApplyApprovedPayment(m, TipoPago.MENSUALIDAD_TOTAL, 100_000m, [], [m], Hoy);

        Assert.Equal(EstadoMembresia.ACTIVA, m.Estado);
    }

    [Fact]
    public void ApplyApprovedPayment_SaldoDeMembresiaCancelada_NoLaReactiva()
    {
        var m = Membresia(1, EstadoMembresia.SUSPENDIDA, Hoy.Date.AddDays(-5));
        m.FechaCancelacion = Hoy.Date.AddDays(-1);

        MembershipDebtRules.ApplyApprovedPayment(m, TipoPago.MENSUALIDAD_TOTAL, 100_000m, [], [m], Hoy);

        Assert.Equal(Hoy.Date.AddDays(25), m.FechaFin);
        Assert.Equal(EstadoMembresia.SUSPENDIDA, m.Estado);
    }

    [Fact]
    public void ApplyApprovedPayment_SaldoDeMembresiaReemplazada_NoLaReactiva()
    {
        var vieja = Membresia(1, EstadoMembresia.VENCIDA, Hoy.Date.AddDays(-10));
        var nueva = Membresia(2, EstadoMembresia.ACTIVA, Hoy.Date.AddDays(25));
        nueva.FechaInicio = Hoy.Date.AddDays(-5);

        MembershipDebtRules.ApplyApprovedPayment(vieja, TipoPago.MENSUALIDAD_TOTAL, 100_000m, [], [vieja, nueva], Hoy);

        Assert.Equal(EstadoMembresia.VENCIDA, vieja.Estado);
    }

    // Octubre liquidado en $0 (caso especial sin asistencias) y noviembre a mitad de precio
    private static readonly List<LiquidacionMensual> OctubreSinCobro =
    [
        new() { UsuarioId = 4, Anio = 2026, Mes = 10, MontoLiquidadoCOP = 0m },
        new() { UsuarioId = 4, Anio = 2026, Mes = 11, MontoLiquidadoCOP = 50_000m }
    ];

    [Fact]
    public void Evaluate_MesLiquidadoEnCero_NoCuentaComoCuotaVencida()
    {
        var m = Membresia(1, EstadoMembresia.VENCIDA, new DateTime(2026, 9, 30));

        var deuda = MembershipDebtRules.Evaluate(m, [m], [], OctubreSinCobro, Hoy);

        // Del 1 de octubre (octubre, $0) y del 31 de octubre (noviembre): solo se debe la segunda
        Assert.Equal(1, deuda.CuotasVencidas);
        Assert.Equal(50_000m, deuda.DeudaCOP);
        Assert.Equal(50_000m, deuda.ValorCuotaCOP);
    }

    [Fact]
    public void Evaluate_SoloDebeUnMesLiquidadoEnCero_NoQuedaEnMora()
    {
        var m = Membresia(1, EstadoMembresia.VENCIDA, new DateTime(2026, 9, 30));

        var deuda = MembershipDebtRules.Evaluate(m, [m], [], OctubreSinCobro, new DateTime(2026, 10, 20));

        Assert.Equal(0, deuda.CuotasVencidas);
        Assert.Equal(0m, deuda.DeudaCOP);
    }

    [Fact]
    public void ApplyApprovedPayment_SaltaLaCuotaLiquidadaEnCeroYActivaLaMembresia()
    {
        var m = Membresia(1, EstadoMembresia.VENCIDA, new DateTime(2026, 9, 30, 18, 0, 0));

        Assert.True(MembershipDebtRules.ApplyApprovedPayment(m, TipoPago.MENSUALIDAD_TOTAL, 50_000m, OctubreSinCobro, [m], Hoy));

        // Octubre no se cobra y la mensualidad cubre del 31 de octubre al 29 de noviembre (la hora se conserva)
        Assert.Equal(new DateTime(2026, 11, 29, 18, 0, 0), m.FechaFin);
        Assert.Equal(0m, m.AbonadoPeriodoAbiertoCOP);
        Assert.Equal(EstadoMembresia.ACTIVA, m.Estado);
        Assert.Equal(0, MembershipDebtRules.Evaluate(m, [m], [], OctubreSinCobro, Hoy).CuotasVencidas);
    }

    [Fact]
    public void ApplyApprovedPayment_MensualidadPorElPrecioDelPlanSobreUnaCuotaMenor_AbonaLoQueSobra()
    {
        // La cuota del 31 de octubre vale la liquidación de noviembre (50.000) y se paga por el precio del plan
        var m = Membresia(1, EstadoMembresia.VENCIDA, new DateTime(2026, 10, 30));

        MembershipDebtRules.ApplyApprovedPayment(m, TipoPago.MENSUALIDAD_TOTAL, 100_000m, OctubreSinCobro, [m], Hoy);

        Assert.Equal(new DateTime(2026, 11, 29), m.FechaFin);
        Assert.Equal(50_000m, m.AbonadoPeriodoAbiertoCOP);
        Assert.Equal(EstadoMembresia.ACTIVA, m.Estado);
    }

    // Caso especial de noviembre con 7 días asistidos: (50.000 / 30) × 7 = 11.666,67
    private static readonly List<LiquidacionMensual> NoviembreConCentavos =
    [
        new() { UsuarioId = 4, Anio = 2026, Mes = 11, MontoLiquidadoCOP = 11_666.67m }
    ];

    [Fact]
    public void Evaluate_LiquidacionConCentavos_CobraLaCuotaEnPesosEnteros()
    {
        var m = Membresia(1, EstadoMembresia.VENCIDA, new DateTime(2026, 10, 30));

        var deuda = MembershipDebtRules.Evaluate(m, [m], [], NoviembreConCentavos, Hoy);

        // El panel muestra $ 11.667: ese es el monto que se puede pagar y el que el servidor acepta
        Assert.Equal(1, deuda.CuotasVencidas);
        Assert.Equal(11_667m, deuda.ValorCuotaCOP);
        Assert.Equal(11_667m, deuda.DeudaCOP);
        Assert.Equal(11_667m, deuda.SaldoCuotaCOP);
    }

    [Fact]
    public void ApplyApprovedPayment_MensualidadPorLaCuotaRedondeada_LaCubreSinDejarCentavos()
    {
        var m = Membresia(1, EstadoMembresia.VENCIDA, new DateTime(2026, 10, 30));

        MembershipDebtRules.ApplyApprovedPayment(m, TipoPago.MENSUALIDAD_TOTAL, 11_667m, NoviembreConCentavos, [m], Hoy);

        Assert.Equal(new DateTime(2026, 11, 29), m.FechaFin);
        Assert.Equal(0m, m.AbonadoPeriodoAbiertoCOP);
        Assert.Equal(EstadoMembresia.ACTIVA, m.Estado);
    }

    [Theory]
    [InlineData(TipoPago.COMPETENCIA)]
    [InlineData(TipoPago.OTRO)]
    public void ApplyApprovedPayment_CompetenciaYOtro_NoTocanLaMembresia(TipoPago tipo)
    {
        var m = Membresia(1, EstadoMembresia.VENCIDA, Hoy.Date.AddDays(-10));
        var finAntes = m.FechaFin;

        Assert.False(MembershipDebtRules.ApplyApprovedPayment(m, tipo, 100_000m, [], [m], Hoy));
        Assert.Equal(finAntes, m.FechaFin);
        Assert.Equal(0m, m.AbonadoPeriodoAbiertoCOP);
    }
}
