using Moq;
using Sportify.Application.DTOs.Memberships;
using Sportify.Application.DTOs.Payments;
using Sportify.Application.DTOs.Users;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;

namespace Sportify.Tests.Services;

public class AlertsServiceTests
{
    [Fact]
    public async Task GetAlertsPanelAsync_GeneratesBirthdayToastOneWeekExpirationOverdueAndProvisionalDocAlerts()
    {
        var refDate = new DateTime(2026, 11, 10, 9, 0, 0); // Día 10 del mes -> ventana días 8 al 15 activa

        var userMock = new Mock<IUserService>();
        userMock.Setup(u => u.GetByIdAsync(4)).ReturnsAsync(new UserDto
        {
            Id = 4,
            Nombre = "Mario",
            Apellido = "Miembro",
            NumeroDocumento = "PROV-000004",
            RequiereActualizarDocumento = true
        });
        userMock.Setup(u => u.GetUpcomingBirthdaysAsync(7, refDate.Date)).ReturnsAsync(new List<UpcomingBirthdayDto>
        {
            new()
            {
                UsuarioId = 4,
                NombreCompleto = "Mario Miembro",
                Rol = "MIEMBRO",
                Mes = 11,
                Dia = 10,
                DiasFaltantes = 0 // Cumpleaños HOY -> Toast
            },
            new()
            {
                UsuarioId = 7,
                NombreCompleto = "Laura Patinadora",
                Rol = "MIEMBRO",
                Mes = 11,
                Dia = 15,
                DiasFaltantes = 5 // Cumpleaños en 5 días -> Calendario 1 semana antes
            }
        });

        var membershipMock = new Mock<IMembershipService>();
        membershipMock.Setup(m => m.GetMembershipsByUserAsync(4)).ReturnsAsync(new List<MembershipDto>
        {
            new()
            {
                Id = 1,
                UsuarioId = 4,
                UsuarioNombre = "Mario Miembro",
                PlanNombre = "Plan Club",
                Estado = "ACTIVA",
                FechaInicio = refDate.AddDays(-25),
                FechaFin = refDate.AddDays(5) // Vence en 5 días (<= 7 días)
            }
        });

        var paymentMock = new Mock<IPaymentService>();
        paymentMock.Setup(p => p.GetOverduePortfolioAsync(4)).ReturnsAsync(new List<OverduePortfolioItemDto>
        {
            new()
            {
                UsuarioId = 4,
                NombreCompleto = "Mario Miembro",
                MesesEnMora = 2,
                DeudaAcumuladaCOP = 200_000m,
                AutorizadoEntrenarEnMora = true
            }
        });

        var service = new AlertsService(userMock.Object, membershipMock.Object, paymentMock.Object);
        var panel = await service.GetAlertsPanelAsync(4, "MIEMBRO", refDate);

        Assert.True(panel.EnVentanaPagoPrimeros15Dias);
        Assert.True(panel.EnVentanaAlertaTemprana8Al15);
        Assert.True(panel.RequiereActualizarDocumentoPropio);
        Assert.Equal(2, panel.ToastsInmediatos.Count); // Documento provisional + Cumpleaños hoy
        Assert.Single(panel.AlertasVencimiento1Semana);
        Assert.Single(panel.AlertasCarteraEnMora);
        Assert.Equal(2, panel.AlertasCumpleanosCalendario7Dias.Count);
    }
}
