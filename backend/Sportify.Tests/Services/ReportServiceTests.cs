using System.Text;
using Microsoft.EntityFrameworkCore;
using Moq;
using Sportify.Application.DTOs.Reports;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Infrastructure.Persistence;
using Sportify.Infrastructure.Reports;
using Sportify.Infrastructure.Repositories;

namespace Sportify.Tests.Services;

public class ReportServiceTests
{
    [Fact]
    public async Task GeneratePaymentsReportAsync_RendersValidPdfBytes()
    {
        var mockRepo = new Mock<IReportRepository>();
        mockRepo.Setup(r => r.GetPaymentsReportDataAsync()).ReturnsAsync(new List<PaymentReportRowDto>
        {
            new()
            {
                Id = 1,
                UsuarioNombre = "Mario Gómez",
                MontoCOP = 120000m,
                Estado = "APROBADO",
                FechaPago = DateTime.UtcNow
            }
        });

        var service = new ReportService(mockRepo.Object, new QuestPdfReportRenderer());
        var bytes = await service.GeneratePaymentsReportAsync();

        Assert.True(bytes.Length > 400);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Fact]
    public async Task GenerateMembersReportAsync_RendersValidPdfBytes()
    {
        var mockRepo = new Mock<IReportRepository>();
        mockRepo.Setup(r => r.GetActiveMembersReportDataAsync()).ReturnsAsync(new List<MemberReportRowDto>
        {
            new()
            {
                NombreCompleto = "Mario Gómez",
                Correo = "mario@sportify.com",
                Categoria = "CLUB · MAYORES",
                FechaRegistro = DateTime.UtcNow
            }
        });

        var service = new ReportService(mockRepo.Object, new QuestPdfReportRenderer());
        var bytes = await service.GenerateMembersReportAsync();

        Assert.True(bytes.Length > 400);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Fact]
    public void ReporteDeMiembros_NoTraeAlPersonal()
    {
        using var context = new SportifyDbContext(
            new DbContextOptionsBuilder<SportifyDbContext>().UseMySQL("Server=localhost;Database=sin_conexion").Options);

        Assert.Contains("'MIEMBRO'", ReportRepository.ActiveMembers(context).ToQueryString());
    }

    [Fact]
    public async Task GenerateLocationsReportAsync_RendersValidPdfBytes()
    {
        var mockRepo = new Mock<IReportRepository>();
        mockRepo.Setup(r => r.GetLocationsReportDataAsync()).ReturnsAsync(new List<LocationReportRowDto>
        {
            new()
            {
                Nombre = "Sede Norte",
                Ciudad = "Bogotá",
                Direccion = "Calle 100 #15-20",
                Telefono = "3001112233",
                Activo = true,
                CreadoEn = DateTime.UtcNow
            }
        });

        var service = new ReportService(mockRepo.Object, new QuestPdfReportRenderer());
        var bytes = await service.GenerateLocationsReportAsync();

        Assert.True(bytes.Length > 400);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Fact]
    public async Task GeneratePerformanceReportAsync_RendersValidPdfBytes()
    {
        var mockRepo = new Mock<IReportRepository>();
        mockRepo.Setup(r => r.GetPerformanceReportDataAsync()).ReturnsAsync(new List<PerformanceReportItemDto>
        {
            new()
            {
                Atleta = "Mario Gómez",
                Competencia = "Copa Metropolitana",
                FechaCompetencia = DateTime.UtcNow,
                FechaUltimaAsistencia = DateTime.UtcNow.AddDays(-2),
                Observaciones = "Puntaje: 9.1 | Desempeño: Alto"
            }
        });

        var service = new ReportService(mockRepo.Object, new QuestPdfReportRenderer());
        var bytes = await service.GeneratePerformanceReportAsync();

        Assert.True(bytes.Length > 400);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }
}
