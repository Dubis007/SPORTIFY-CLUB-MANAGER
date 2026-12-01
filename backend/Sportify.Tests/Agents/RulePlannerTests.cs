using Sportify.Infrastructure.Agents;

namespace Sportify.Tests.Agents;

/// <summary>Pruebas de la función de utilidad (riesgo de abandono) del asesor en modo simulado.</summary>
public class RulePlannerTests
{
    private static MiembroPorVencer Miembro(int diasRestantes, string estado = "ACTIVA")
        => new(1, "Mario Miembro", 1, "Plan Premium", estado, DateTime.UtcNow.AddDays(diasRestantes), diasRestantes);

    private static ResumenAsistencia Asistencia(int presentes) => new(1, 30, presentes, presentes, null);

    private static ResumenPagos Pagos(int rechazados = 0, int pendientes = 0) => new(1, 1, rechazados, pendientes, null, null);

    [Fact]
    public void VenceProntoYNoAsiste_RiesgoAlto_ProponeExtenderGracia()
    {
        var eval = RulePlanner.EvaluarRiesgo(Miembro(2), Asistencia(0), Pagos());

        Assert.Equal(75, eval.Puntaje);
        Assert.Equal("EXTENDER_GRACIA_7_DIAS", eval.Accion);
        Assert.Equal("ALTA", eval.Prioridad);
    }

    [Fact]
    public void VenceEnUnaSemanaYAsistePoco_RiesgoMedio_ProponeContactar()
    {
        var eval = RulePlanner.EvaluarRiesgo(Miembro(6), Asistencia(2), Pagos());

        Assert.Equal(45, eval.Puntaje);
        Assert.Equal("CONTACTAR", eval.Accion);
    }

    [Fact]
    public void MiembroActivoYPuntual_SinAccion()
    {
        var eval = RulePlanner.EvaluarRiesgo(Miembro(9), Asistencia(10), Pagos());

        Assert.Equal(10, eval.Puntaje);
        Assert.Null(eval.Accion);
    }

    [Fact]
    public void PagosRechazados_AumentanElRiesgo()
    {
        var sin = RulePlanner.EvaluarRiesgo(Miembro(9), Asistencia(10), Pagos());
        var con = RulePlanner.EvaluarRiesgo(Miembro(9), Asistencia(10), Pagos(rechazados: 2));

        Assert.Equal(sin.Puntaje + 20, con.Puntaje);
        Assert.Equal("OFRECER_CAMBIO_PLAN", con.Accion);
    }

    [Fact]
    public void PuntajeNuncaSuperaCien()
    {
        var eval = RulePlanner.EvaluarRiesgo(Miembro(-3, "VENCIDA"), Asistencia(0), Pagos(rechazados: 5, pendientes: 2));

        Assert.Equal(100, eval.Puntaje);
    }
}
