using Moq;
using Sportify.Application.DTOs.Payments;
using Sportify.Application.DTOs.Users;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;

namespace Sportify.Tests.Services;

public class AlertsServiceTests
{
    [Fact]
    public async Task GetAlertsPanelAsync_GeneratesBirthdayToastFeeDueOverdueAndProvisionalDocAlerts()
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

        var paymentMock = new Mock<IPaymentService>();
        paymentMock.Setup(p => p.GetOverduePortfolioAsync(4)).ReturnsAsync(new List<OverduePortfolioItemDto>
        {
            new()
            {
                UsuarioId = 4,
                NombreCompleto = "Mario Miembro",
                MesesEnMora = 2,
                DeudaAcumuladaCOP = 200_000m,
                AutorizadoEntrenarEnMora = true,
                Membresias =
                [
                    // La cancelada está en mora: va en la cartera y no en las cuotas por pagar
                    new() { MembresiaId = 1, Plan = "Plan Club", CuotasVencidas = 2, CuotasPorPagar = 1, FechaLimitePago = new DateTime(2026, 8, 15) },
                    new()
                    {
                        MembresiaId = 2,
                        Plan = "Plan Club",
                        CuotasPorPagar = 1,
                        PorPagarCOP = 80_000m,
                        PeriodoDesde = new DateTime(2026, 10, 1),
                        PeriodoHasta = new DateTime(2026, 10, 31),
                        FechaLimitePago = new DateTime(2026, 11, 15) // Se paga en 5 días (<= 7 días)
                    },
                    new() { MembresiaId = 3, Plan = "Plan Club", FechaLimitePago = new DateTime(2026, 11, 15) } // Periodo en curso
                ]
            }
        });

        var service = new AlertsService(userMock.Object, paymentMock.Object);
        var panel = await service.GetAlertsPanelAsync(4, "MIEMBRO", refDate);

        Assert.True(panel.EnVentanaPagoPrimeros15Dias);
        Assert.True(panel.EnVentanaAlertaTemprana8Al15);
        Assert.True(panel.RequiereActualizarDocumentoPropio);
        Assert.Equal(2, panel.ToastsInmediatos.Count); // Documento provisional + Cumpleaños hoy
        var cuota = Assert.Single(panel.AlertasVencimiento1Semana);
        Assert.Equal("CUOTA_POR_PAGAR_7_DIAS", cuota.Tipo);
        Assert.Equal(5, cuota.DiasRestantes);
        Assert.Equal(80_000m, cuota.MontoAsociadoCOP);
        Assert.Contains("del 01/10/2026 al 31/10/2026 se paga hasta el 15/11/2026", cuota.Mensaje);
        Assert.Single(panel.AlertasCarteraEnMora);
        Assert.Equal(2, panel.AlertasCumpleanosCalendario7Dias.Count);
    }

    [Theory]
    [InlineData("2026-11-07", 0)] // Faltan 8 días
    [InlineData("2026-11-08", 1)]
    [InlineData("2026-11-15", 1)]
    [InlineData("2026-11-16", 0)] // Ya es mora
    public async Task GetAlertsPanelAsync_CuotaPorPagar_SeAvisaUnaSemanaAntesDeLaFechaLimite(string hoy, int alertas)
    {
        var paymentMock = new Mock<IPaymentService>();
        paymentMock.Setup(p => p.GetOverduePortfolioAsync(null)).ReturnsAsync(new List<OverduePortfolioItemDto>
        {
            new()
            {
                UsuarioId = 4,
                NombreCompleto = "Mario Miembro",
                Membresias = [new() { MembresiaId = 1, CuotasPorPagar = 1, FechaLimitePago = new DateTime(2026, 11, 15) }]
            }
        });
        var userMock = new Mock<IUserService>();
        userMock.Setup(u => u.GetUpcomingBirthdaysAsync(7, It.IsAny<DateTime?>())).ReturnsAsync(new List<UpcomingBirthdayDto>());

        var panel = await new AlertsService(userMock.Object, paymentMock.Object)
            .GetAlertsPanelAsync(2, "CONTADOR", DateTime.Parse(hoy));

        Assert.Equal(alertas, panel.AlertasVencimiento1Semana.Count);
    }

    [Theory]
    [InlineData("MIEMBRO", true, true)]
    [InlineData("ENTRENADOR", true, true)]
    [InlineData("MIEMBRO", false, false)]
    [InlineData("ENTRENADOR", false, false)]
    [InlineData("ADMIN", true, false)]
    [InlineData("CONTADOR", true, false)]
    public async Task GetAlertsPanelAsync_DocumentoProvisional_SoloGeneraAlertaYToastParaMiembroYEntrenador(
        string rol,
        bool documentoProvisional,
        bool debeGenerarAlerta)
    {
        var refDate = new DateTime(2026, 11, 10, 9, 0, 0);
        var userMock = new Mock<IUserService>();
        userMock.Setup(u => u.GetByIdAsync(10)).ReturnsAsync(new UserDto
        {
            Id = 10,
            Nombre = "Usuario",
            Apellido = rol,
            NumeroDocumento = documentoProvisional ? "PROV-000010" : "1012345678",
            RequiereActualizarDocumento = documentoProvisional
        });
        userMock.Setup(u => u.GetUpcomingBirthdaysAsync(7, refDate.Date))
            .ReturnsAsync(new List<UpcomingBirthdayDto>());

        var paymentMock = new Mock<IPaymentService>();
        paymentMock.Setup(p => p.GetOverduePortfolioAsync(It.IsAny<int?>()))
            .ReturnsAsync(new List<OverduePortfolioItemDto>());

        var panel = await new AlertsService(userMock.Object, paymentMock.Object)
            .GetAlertsPanelAsync(10, rol, refDate);

        Assert.Equal(debeGenerarAlerta, panel.RequiereActualizarDocumentoPropio);
        Assert.Equal(
            debeGenerarAlerta ? 1 : 0,
            panel.ToastsInmediatos.Count(t => t.Tipo == "ACTUALIZAR_DOCUMENTO_PROVISIONAL"));
    }
}
