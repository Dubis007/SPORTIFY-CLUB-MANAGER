using Moq;
using Sportify.Application.DTOs.Users;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;
using Sportify.Domain.Rules;

namespace Sportify.Tests.Services;

public class ModalityAndCategoryRulesTests
{
    [Theory]
    [InlineData(5, "PRECLUB")]
    [InlineData(6, "PRECLUB")]
    [InlineData(7, "MENORES")]
    [InlineData(8, "MENORES")]
    [InlineData(9, "MENORES")]
    [InlineData(10, "MENORES")]
    [InlineData(11, "TRANSICION")]
    [InlineData(12, "TRANSICION")]
    [InlineData(13, "TRANSICION")]
    [InlineData(14, "PREJUVENIL")]
    [InlineData(15, "JUVENIL")]
    [InlineData(17, "JUVENIL")]
    [InlineData(18, "MAYORES")]
    [InlineData(25, "MAYORES")]
    public void ResolveClubCategoryByAge_MatchesExactColombianSkatingAgeBrackets(int age, string expectedCategory)
    {
        Assert.Equal(expectedCategory, SportifyCategoryRules.ResolveClubCategoryByAge(age));
    }

    [Theory]
    [InlineData("CC")]
    [InlineData("TI")]
    [InlineData("cc")]
    [InlineData("ti")]
    public void ValidateDocumentType_AllowsOnlyCcAndTi(string docType)
    {
        var result = SportifyCategoryRules.ValidateDocumentType(docType);
        Assert.Contains(result, SportifyCategoryRules.AllowedDocumentTypes);
    }

    [Theory]
    [InlineData("CE")]
    [InlineData("PASAPORTE")]
    [InlineData("NIT")]
    [InlineData("RC")]
    public void ValidateDocumentType_InvalidType_ThrowsArgumentException(string invalidType)
    {
        Assert.Throws<ArgumentException>(() => SportifyCategoryRules.ValidateDocumentType(invalidType));
    }

    [Fact]
    public async Task PromoteToClubAsync_MovesMemberFromEscuelaToClub_AndCalculatesAgeCategory()
    {
        var refToday = Sportify.Domain.Time.ColombiaClock.Today;
        var member = new Usuario
        {
            Id = 10,
            Nombre = "Camilo",
            Apellido = "Patinador",
            Correo = "camilo@sportify.com",
            SedeId = SportifyCategoryRules.EscuelaSedeId,
            Sede = new Sede { Id = 1, Nombre = "ESCUELA" },
            Categoria = "AVANZADO",
            FechaNacimiento = refToday.AddYears(-12) // 12 años -> TRANSICION en CLUB
        };

        var sedeClub = new Sede { Id = 2, Nombre = "CLUB", Direccion = "Sede Competitiva Club", Ciudad = "Bogota" };
        var repoMock = new Mock<IUserRepository>();
        repoMock.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(member);
        repoMock.Setup(r => r.GetSedeByIdAsync(2)).ReturnsAsync(sedeClub);

        var service = new UserService(repoMock.Object);
        var promoted = await service.PromoteToClubAsync(10);

        Assert.Equal(SportifyCategoryRules.ClubSedeId, promoted.SedeId);
        Assert.Equal("CLUB", promoted.Modalidad);
        Assert.Equal("TRANSICION", promoted.Categoria);
        repoMock.Verify(r => r.UpdateAsync(member), Times.Once);
    }

    [Fact]
    public async Task PromoteToClubAsync_AsignaLaSedeClubExistenteSinCrearOtraInstancia()
    {
        var sedeClub = new Sede { Id = 2, Nombre = "CLUB", Direccion = "Sede Competitiva Club", Ciudad = "Bogota" };
        var member = new Usuario
        {
            Id = 12,
            Nombre = "Lina",
            Apellido = "Escuela",
            SedeId = SportifyCategoryRules.EscuelaSedeId,
            Sede = new Sede { Id = 1, Nombre = "ESCUELA" }
        };

        var repoMock = new Mock<IUserRepository>();
        repoMock.Setup(r => r.GetByIdAsync(12)).ReturnsAsync(member);
        repoMock.Setup(r => r.GetSedeByIdAsync(2)).ReturnsAsync(sedeClub);

        await new UserService(repoMock.Object).PromoteToClubAsync(12);

        // La misma instancia que entregó el repositorio, con su dirección y ciudad intactas
        Assert.Same(sedeClub, member.Sede);
        Assert.Equal("Sede Competitiva Club", member.Sede!.Direccion);
        Assert.Equal("Bogota", member.Sede.Ciudad);
    }

    [Fact]
    public async Task PromoteToClubAsync_SinSedeClubRegistrada_RechazaSinGuardar()
    {
        var member = new Usuario { Id = 13, Nombre = "Ana", SedeId = 1 };
        var repoMock = new Mock<IUserRepository>();
        repoMock.Setup(r => r.GetByIdAsync(13)).ReturnsAsync(member);

        await Assert.ThrowsAsync<InvalidOperationException>(() => new UserService(repoMock.Object).PromoteToClubAsync(13));
        repoMock.Verify(r => r.UpdateAsync(It.IsAny<Usuario>()), Times.Never);
    }

    [Fact]
    public async Task AssignCategoryAsync_AllowsCoachOrAdminToPlaceTalentedMinorIntoTransicion()
    {
        var refToday = Sportify.Domain.Time.ColombiaClock.Today;
        var talentedMinor = new Usuario
        {
            Id = 11,
            Nombre = "Sofía",
            Apellido = "Talento",
            Correo = "sofia@sportify.com",
            SedeId = SportifyCategoryRules.ClubSedeId,
            Sede = new Sede { Id = 2, Nombre = "CLUB" },
            Categoria = "MENORES",
            FechaNacimiento = refToday.AddYears(-9) // 9 años (Menores), promovida manualmente a entrenar con Transición
        };

        var repoMock = new Mock<IUserRepository>();
        repoMock.Setup(r => r.GetByIdAsync(11)).ReturnsAsync(talentedMinor);

        var service = new UserService(repoMock.Object);
        var updated = await service.AssignCategoryAsync(11, new AssignCategoryDto
        {
            Categoria = "TRANSICION"
        });

        Assert.Equal("TRANSICION", updated.Categoria);
        Assert.True(updated.CategoriaAsignadaManualmente);
        Assert.Equal(9, updated.Edad);
    }

    [Fact]
    public async Task GetAllAsync_FiltersByCategoryAndExactAgeForMenoresAndTransicion()
    {
        var refToday = Sportify.Domain.Time.ColombiaClock.Today;
        var repoMock = new Mock<IUserRepository>();
        repoMock.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<Usuario>
        {
            new() { Id = 1, Nombre = "Niño8", SedeId = 2, FechaNacimiento = refToday.AddYears(-8) },
            new() { Id = 2, Nombre = "Niño9", SedeId = 2, FechaNacimiento = refToday.AddYears(-9) },
            new() { Id = 3, Nombre = "Joven12", SedeId = 2, FechaNacimiento = refToday.AddYears(-12) }
        });

        var service = new UserService(repoMock.Object);
        var menores8 = (await service.GetAllAsync(modalidad: "CLUB", categoria: "MENORES", edad: 8)).ToList();

        var single = Assert.Single(menores8);
        Assert.Equal("Niño8", single.Nombre);
        Assert.Equal("MENORES", single.Categoria);
        Assert.Equal(8, single.Edad);
    }
}
