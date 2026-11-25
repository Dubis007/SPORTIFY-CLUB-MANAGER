using Moq;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;

namespace Sportify.Tests.Services;

/// <summary>HU-CONT-03 y HU-MIE-04: el deportista consulta qué pagó, cuándo se revisó y por qué se rechazó.</summary>
public class MemberPaymentHistoryTests
{
    [Fact]
    public async Task GetPaymentsAsync_PagoRechazado_TraeElMotivoYLaFechaDeRevision()
    {
        var revisado = new DateTime(2026, 11, 25, 9, 30, 0);
        var repo = new Mock<IMemberProfileRepository>();
        repo.Setup(r => r.GetMembershipsByUserIdAsync(8)).ReturnsAsync([]);
        repo.Setup(r => r.GetPaymentsByUserIdAsync(8)).ReturnsAsync(
        [
            new Pago
            {
                Id = 31,
                UsuarioId = 8,
                TipoPago = TipoPago.ABONO_PARCIAL,
                MontoCOP = 25_000m,
                Estado = EstadoPago.RECHAZADO,
                FechaAprobacion = revisado,
                ComentarioRechazo = "El comprobante no corresponde a esta fecha.",
                Membresia = new Membresia { PlanMembresia = new PlanMembresia { Nombre = "Plan Básico" } }
            },
            new Pago
            {
                Id = 30,
                UsuarioId = 8,
                TipoPago = TipoPago.COMPETENCIA,
                DescripcionConcepto = "Inscripción a competencia: Torneo Relámpago",
                MontoCOP = 50_000m,
                Estado = EstadoPago.PENDIENTE
            }
        ]);

        var pagos = (await new MemberProfileService(repo.Object, Mock.Of<IUserRepository>()).GetPaymentsAsync(8)).Payments.ToList();

        Assert.Equal(("RECHAZADO", "ABONO_PARCIAL", "Plan Básico"), (pagos[0].Estado, pagos[0].TipoPago, pagos[0].Plan));
        Assert.Equal("El comprobante no corresponde a esta fecha.", pagos[0].ComentarioRechazo);
        Assert.Equal(revisado, pagos[0].FechaAprobacion);
        Assert.Equal(("COMPETENCIA", "Inscripción a competencia: Torneo Relámpago"), (pagos[1].TipoPago, pagos[1].Concepto));
        Assert.Null(pagos[1].FechaAprobacion);
        Assert.Null(pagos[1].ComentarioRechazo);
    }
}
