using System.ComponentModel.DataAnnotations;
using Moq;
using Sportify.Application.DTOs.Competitions;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;

namespace Sportify.Tests.Services;

public class CompetitionServiceTests
{
    [Fact]
    public async Task CreateAsync_ValidCompetition_PersistsAndMapsDto()
    {
        var mockRepo = new Mock<ICompetitionRepository>();
        var service = new CompetitionService(mockRepo.Object);

        var dto = await service.CreateAsync(new SaveCompetitionDto
        {
            Nombre = "Copa Metropolitana 2026",
            Descripcion = "Torneo oficial interclubes",
            Ubicacion = "Estadio Norte",
            FechaInicio = new DateTime(2026, 11, 15, 14, 0, 0, DateTimeKind.Utc),
            FechaFin = new DateTime(2026, 11, 15, 17, 0, 0, DateTimeKind.Utc)
        });

        Assert.Equal("Copa Metropolitana 2026", dto.Nombre);
        Assert.Equal("Estadio Norte", dto.Ubicacion);
        mockRepo.Verify(r => r.AddAsync(It.IsAny<Competencia>()), Times.Once);
    }

    private static SaveCompetitionDto Competencia(DateTime inicio, DateTime fin) => new()
    {
        Nombre = "Copa Metropolitana 2026",
        Ubicacion = "Estadio Norte",
        FechaInicio = inicio,
        FechaFin = fin
    };

    public static TheoryData<DateTime, DateTime, string> HorariosInvalidos => new()
    {
        { new DateTime(2026, 11, 15, 17, 0, 0), new DateTime(2026, 11, 15, 14, 0, 0), "posterior a la de inicio" },
        { new DateTime(2026, 11, 15, 14, 0, 0), new DateTime(2026, 11, 15, 14, 0, 0), "posterior a la de inicio" },
        { default, new DateTime(2026, 11, 15, 14, 0, 0), "fecha de inicio debe estar entre" },
        { new DateTime(2026, 11, 15, 14, 0, 0), default, "fecha de fin debe estar entre" },
        { new DateTime(2926, 11, 15, 14, 0, 0), new DateTime(2926, 11, 16, 14, 0, 0), "fecha de inicio debe estar entre" }
    };

    [Theory]
    [MemberData(nameof(HorariosInvalidos))]
    public async Task CompetenciaConHorarioInvalido_NoSeCreaNiSeEdita(DateTime inicio, DateTime fin, string motivo)
    {
        var mockRepo = new Mock<ICompetitionRepository>();
        mockRepo.Setup(r => r.GetByIdAsync(7)).ReturnsAsync(new Competencia { Id = 7, Nombre = "Torneo Clausura" });
        var service = new CompetitionService(mockRepo.Object);

        var alCrear = await Assert.ThrowsAsync<ArgumentException>(() => service.CreateAsync(Competencia(inicio, fin)));
        var alEditar = await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateAsync(7, Competencia(inicio, fin)));

        Assert.Contains(motivo, alCrear.Message);
        Assert.Equal(alCrear.Message, alEditar.Message);
        mockRepo.Verify(r => r.AddAsync(It.IsAny<Competencia>()), Times.Never);
        mockRepo.Verify(r => r.UpdateAsync(It.IsAny<Competencia>()), Times.Never);
    }

    [Fact]
    public void DatosDeLaCompetencia_TienenLimites()
    {
        static bool Valido(object dto) => Validator.TryValidateObject(dto, new ValidationContext(dto), null, true);
        SaveCompetitionDto Nueva() => Competencia(new DateTime(2026, 11, 15), new DateTime(2026, 11, 16));

        Assert.True(Valido(Nueva()));
        foreach (var texto in new[] { "", new string('c', 201) })
        {
            var sinNombre = Nueva();
            sinNombre.Nombre = texto;
            Assert.False(Valido(sinNombre));

            var sinLugar = Nueva();
            sinLugar.Ubicacion = texto;
            Assert.False(Valido(sinLugar));
        }

        var notasLargas = Nueva();
        notasLargas.Descripcion = new string('n', 1001);
        Assert.False(Valido(notasLargas));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(500)]
    [InlineData(999)]
    public async Task CompetenciaConCostoMenorAMilCOP_SeRechazaEnCrearYEditar(decimal costoInvalido)
    {
        var mockRepo = new Mock<ICompetitionRepository>();
        mockRepo.Setup(r => r.GetByIdAsync(7)).ReturnsAsync(new Competencia { Id = 7, Nombre = "Copa", CostoInscripcionCOP = 50_000m });
        var service = new CompetitionService(mockRepo.Object);
        var dto = Competencia(new DateTime(2026, 11, 15, 10, 0, 0), new DateTime(2026, 11, 15, 14, 0, 0));
        dto.CostoInscripcionCOP = costoInvalido;

        var alCrear = await Assert.ThrowsAsync<ArgumentException>(() => service.CreateAsync(dto));
        var alEditar = await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateAsync(7, dto));

        Assert.Contains("$1.000", alCrear.Message);
        Assert.Contains("$1.000", alEditar.Message);
        mockRepo.Verify(r => r.AddAsync(It.IsAny<Competencia>()), Times.Never);
        mockRepo.Verify(r => r.UpdateAsync(It.IsAny<Competencia>()), Times.Never);
    }

    [Fact]
    public async Task CompetenciaConCostoMinimoMilCOP_SeAceptaEnCrearYEditar()
    {
        var existente = new Competencia { Id = 7, Nombre = "Copa", CostoInscripcionCOP = 50_000m };
        var mockRepo = new Mock<ICompetitionRepository>();
        mockRepo.Setup(r => r.GetByIdAsync(7)).ReturnsAsync(existente);
        var service = new CompetitionService(mockRepo.Object);
        var dto = Competencia(new DateTime(2026, 11, 15, 10, 0, 0), new DateTime(2026, 11, 15, 14, 0, 0));
        dto.CostoInscripcionCOP = 1_000m;

        var creada = await service.CreateAsync(dto);
        var editada = await service.UpdateAsync(7, dto);

        Assert.Equal(1_000m, creada.CostoInscripcionCOP);
        Assert.Equal(1_000m, editada!.CostoInscripcionCOP);
    }

    [Fact]
    public async Task DeleteAsync_ActiveCompetition_SetsEliminadoEnTimestamp()
    {
        var comp = new Competencia { Id = 7, Nombre = "Torneo Clausura", EliminadoEn = null };
        var mockRepo = new Mock<ICompetitionRepository>();
        mockRepo.Setup(r => r.GetByIdAsync(7)).ReturnsAsync(comp);

        var service = new CompetitionService(mockRepo.Object);
        var deleted = await service.DeleteAsync(7);

        Assert.True(deleted);
        Assert.NotNull(comp.EliminadoEn);
        mockRepo.Verify(r => r.UpdateAsync(comp), Times.Once);
    }

    [Fact]
    public void CompetitionsController_GetAll_PermiteConsultaAContadorYRestoDeRoles()
    {
        var method = typeof(Sportify.Api.Controllers.CompetitionsController).GetMethod(nameof(Sportify.Api.Controllers.CompetitionsController.GetAll));
        Assert.NotNull(method);
        var authorizeAttr = Assert.Single(
            method!.GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), inherit: true)
                .Cast<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>());

        var roles = (authorizeAttr.Roles ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Assert.Contains("ADMIN", roles);
        Assert.Contains("CONTADOR", roles);
        Assert.Contains("ENTRENADOR", roles);
        Assert.Contains("MIEMBRO", roles);
    }
}
