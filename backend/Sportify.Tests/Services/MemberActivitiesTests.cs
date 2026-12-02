using Microsoft.EntityFrameworkCore;
using Moq;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;
using Sportify.Infrastructure.Persistence;
using Sportify.Infrastructure.Repositories;

namespace Sportify.Tests.Services;

public class MemberActivitiesTests
{
    [Theory]
    [InlineData(2, "CLUB", null, "2000-07-07", "General,Mayores")]
    [InlineData(2, "CLUB", "JUVENIL", "2000-07-07", "General,Juvenil")]
    [InlineData(1, "ESCUELA", null, "2012-03-10", "General")]
    [InlineData(7, "Sede CLUB Norte", null, "2000-07-07", "General,Mayores")]
    public async Task GetActivitiesAsync_ProximosEntrenamientos_SonLosDeSuCategoriaYLosGenerales(
        int sedeId,
        string sede,
        string? categoria,
        string nacimiento,
        string esperados)
    {
        var repo = new Mock<IMemberProfileRepository>();
        repo.Setup(r => r.GetUserByIdAsync(8)).ReturnsAsync(new Usuario
        {
            Id = 8,
            SedeId = sedeId,
            Sede = new Sede { Id = sedeId, Nombre = sede },
            Categoria = categoria,
            FechaNacimiento = DateTime.Parse(nacimiento)
        });
        repo.Setup(r => r.GetUpcomingTrainingsAsync(It.IsAny<DateTime>())).ReturnsAsync(
        [
            new Entrenamiento { Id = 1, Titulo = "General" },
            new Entrenamiento { Id = 2, Titulo = "Mayores", Categoria = "MAYORES" },
            new Entrenamiento { Id = 3, Titulo = "Juvenil", Categoria = "juvenil" }
        ]);
        repo.Setup(r => r.GetAttendancesByUserIdAsync(8)).ReturnsAsync([]);
        repo.Setup(r => r.GetCompetitionsByUserIdAsync(8)).ReturnsAsync([]);

        var actividades = await new MemberProfileService(repo.Object, Mock.Of<IUserRepository>()).GetActivitiesAsync(8);

        Assert.Equal(esperados, string.Join(",", actividades.UpcomingTrainings.Select(t => t.Titulo)));
    }

    [Fact]
    public void UpcomingTrainingsQuery_FiltraPorFechaFinParaMantenerSesionesEnCurso()
    {
        using var context = new SportifyDbContext(
            new DbContextOptionsBuilder<SportifyDbContext>().UseMySQL("Server=localhost;Database=sin_conexion").Options);

        var sql = MemberProfileRepository.UpcomingTrainingsQuery(context, new DateTime(2026, 12, 2, 16, 30, 0)).ToQueryString();

        Assert.Contains("FechaFin", sql);
        Assert.DoesNotContain("`FechaHora` >=", sql);
    }
}
