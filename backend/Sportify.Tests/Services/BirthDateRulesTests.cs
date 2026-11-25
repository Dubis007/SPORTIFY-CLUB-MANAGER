using Moq;
using Sportify.Application.DTOs.Users;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;
using Sportify.Domain.Rules;
using Sportify.Domain.Time;

namespace Sportify.Tests.Services;

public class BirthDateRulesTests
{
    private static Usuario Gina() =>
        new() { Id = 8, Nombre = "Gina", Apellido = "Gómez", Correo = "gina@sportify.com", FechaNacimiento = new DateTime(2016, 2, 2) };

    private static UpdateUserDto Edicion(DateTime? fecha) =>
        new() { Nombre = "Gina", Apellido = "Gómez", Correo = "gina@sportify.com", FechaNacimiento = fecha };

    [Fact]
    public void ValidateBirthDate_AceptaDesde1900HastaHoyYQuitaLaHora()
    {
        Assert.Null(SportifyCategoryRules.ValidateBirthDate(null));
        Assert.Equal(new DateTime(1900, 1, 1), SportifyCategoryRules.ValidateBirthDate(new DateTime(1900, 1, 1)));
        Assert.Equal(ColombiaClock.Today, SportifyCategoryRules.ValidateBirthDate(ColombiaClock.Today.AddHours(20)));
    }

    [Fact]
    public void ValidateBirthDate_RechazaUnaFuturaYUnAnioMalEscrito()
    {
        foreach (var fecha in new[] { ColombiaClock.Today.AddDays(1), new DateTime(1899, 12, 31), new DateTime(12, 3, 10) })
        {
            var ex = Assert.Throws<ArgumentException>(() => SportifyCategoryRules.ValidateBirthDate(fecha));
            Assert.Contains("entre 1900 y hoy", ex.Message);
        }
    }

    [Fact]
    public async Task LaCuentaYElPerfil_NoGuardanUnaFechaFutura()
    {
        var futura = ColombiaClock.Today.AddYears(1);
        var gina = Gina();
        var usuarios = new Mock<IUserRepository>();
        usuarios.Setup(r => r.GetByIdAsync(8)).ReturnsAsync(gina);
        var perfiles = new Mock<IMemberProfileRepository>();
        perfiles.Setup(r => r.GetUserByIdAsync(8)).ReturnsAsync(gina);
        var cuentas = new UserService(usuarios.Object);

        await Assert.ThrowsAsync<ArgumentException>(() => cuentas.CreateAsync(new CreateUserDto
        {
            Nombre = "Nueva",
            Apellido = "Cuenta",
            Correo = "nueva@sportify.com",
            Contrasena = "Password2026!",
            RolNombre = "MIEMBRO",
            FechaNacimiento = futura
        }));
        await Assert.ThrowsAsync<ArgumentException>(() => cuentas.UpdateAsync(8, Edicion(futura)));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            new MemberProfileService(perfiles.Object, usuarios.Object).UpdateBirthDateAsync(8, futura));

        Assert.Equal(new DateTime(2016, 2, 2), gina.FechaNacimiento);
        usuarios.Verify(r => r.CreateAsync(It.IsAny<Usuario>(), It.IsAny<string>()), Times.Never);
        usuarios.Verify(r => r.UpdateAsync(It.IsAny<Usuario>()), Times.Never);
        perfiles.Verify(r => r.UpdateUserAsync(It.IsAny<Usuario>()), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_UnaFechaAntiguaFueraDeRango_NoImpideOtrosCambios()
    {
        var gina = Gina();
        gina.FechaNacimiento = new DateTime(1812, 1, 1);
        var usuarios = new Mock<IUserRepository>();
        usuarios.Setup(r => r.GetByIdAsync(8)).ReturnsAsync(gina);

        await new UserService(usuarios.Object).UpdateAsync(8, Edicion(new DateTime(1812, 1, 1)));

        usuarios.Verify(r => r.UpdateAsync(gina), Times.Once);
    }
}
