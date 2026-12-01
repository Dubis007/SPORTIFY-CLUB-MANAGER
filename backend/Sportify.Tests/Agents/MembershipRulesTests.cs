using Sportify.Domain.Enums;
using Sportify.Infrastructure.Agents;

namespace Sportify.Tests.Agents;

/// <summary>Pruebas del agente reactivo: cada regla condición → acción con fechas fijas.</summary>
public class MembershipRulesTests
{
    private static readonly DateTime Ahora = new(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc);
    private static readonly HashSet<(string, int)> SinAvisos = [];

    private static MembresiaPercibida Membresia(int id, DateTime fin, EstadoMembresia estado = EstadoMembresia.ACTIVA)
        => new(id, 100 + id, $"Miembro {id}", estado, fin);

    private static PagoPercibido Pago(int id, DateTime fecha, EstadoPago estado = EstadoPago.PENDIENTE)
        => new(id, 200 + id, $"Miembro {id}", estado, fecha, 50000m);

    [Fact]
    public void R1_MembresiaActivaConFechaFinPasada_SeMarcaVencida()
    {
        var acciones = MembershipRules.Evaluar([Membresia(1, Ahora.AddDays(-1))], [], Ahora, SinAvisos);

        var accion = Assert.Single(acciones);
        Assert.Equal("R1", accion.Regla);
        Assert.Equal(MembershipRules.TipoVencida, accion.Tipo);
        Assert.True(accion.MarcarVencida);
    }

    [Fact]
    public void R2_MembresiaQueVenceEnDosDias_GeneraAlertaPorVencer()
    {
        var acciones = MembershipRules.Evaluar([Membresia(2, Ahora.AddDays(2))], [], Ahora, SinAvisos);

        var accion = Assert.Single(acciones);
        Assert.Equal("R2", accion.Regla);
        Assert.False(accion.MarcarVencida);
        Assert.Contains("2 día(s)", accion.Mensaje);
    }

    [Fact]
    public void R2_NoRepiteAlertaYaNotificada()
    {
        var avisados = new HashSet<(string, int)> { (MembershipRules.TipoPorVencer, 2) };

        var acciones = MembershipRules.Evaluar([Membresia(2, Ahora.AddDays(2))], [], Ahora, avisados);

        Assert.Empty(acciones);
    }

    [Fact]
    public void MembresiaLejosDeVencer_NoDisparaNingunaRegla()
    {
        var acciones = MembershipRules.Evaluar([Membresia(3, Ahora.AddDays(20))], [], Ahora, SinAvisos);

        Assert.Empty(acciones);
    }

    [Fact]
    public void MembresiaNoActiva_SeIgnora()
    {
        var acciones = MembershipRules.Evaluar([Membresia(4, Ahora.AddDays(-10), EstadoMembresia.SUSPENDIDA)], [], Ahora, SinAvisos);

        Assert.Empty(acciones);
    }

    [Fact]
    public void R3_PagoPendienteHaceMasDeCincoDias_GeneraAlertaPagoEstancado()
    {
        var acciones = MembershipRules.Evaluar([], [Pago(5, Ahora.AddDays(-6)), Pago(6, Ahora.AddDays(-2))], Ahora, SinAvisos);

        var accion = Assert.Single(acciones);
        Assert.Equal("R3", accion.Regla);
        Assert.Equal(5, accion.EntidadId);
    }

    [Fact]
    public void R3_PagoAprobadoAntiguo_NoGeneraAlerta()
    {
        var acciones = MembershipRules.Evaluar([], [Pago(7, Ahora.AddDays(-30), EstadoPago.APROBADO)], Ahora, SinAvisos);

        Assert.Empty(acciones);
    }
}
