using Microsoft.EntityFrameworkCore;
using Moq;
using Sportify.Application.DTOs.Users;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;
using Sportify.Domain.Rules;
using Sportify.Infrastructure.Persistence;

namespace Sportify.Tests.Services;

/// <summary>Tema de la cuenta: claro, oscuro o según el sistema (el claro u oscuro del dispositivo).</summary>
public class ThemePreferenceTests
{
    [Theory]
    [InlineData("light", "light")]
    [InlineData(" Dark ", "dark")]
    [InlineData("SYSTEM", "system")]
    [InlineData(null, "system")]
    [InlineData("", "system")]
    [InlineData("   ", "system")]
    public void NormalizeThemePreference_AceptaClaroOscuroYSistema(string? recibido, string guardado)
    {
        Assert.Equal(guardado, SportifyCategoryRules.NormalizeThemePreference(recibido));
    }

    [Theory]
    [InlineData("auto")]
    [InlineData("azul")]
    public void NormalizeThemePreference_OtroValor_SeRechaza(string recibido)
    {
        var ex = Assert.Throws<ArgumentException>(() => SportifyCategoryRules.NormalizeThemePreference(recibido));
        Assert.Contains("'system'", ex.Message);
    }

    [Theory]
    [InlineData("light", "light")]
    [InlineData("dark", "dark")]
    [InlineData("system", "system")]
    [InlineData(null, "system")]
    [InlineData("azul", "system")]
    public void StoredThemePreferenceOrSystem_ConservaClaroYOscuroYLoDemasSigueAlDispositivo(string? guardado, string enviado)
    {
        Assert.Equal(enviado, SportifyCategoryRules.StoredThemePreferenceOrSystem(guardado));
    }

    [Fact]
    public async Task CreateAsync_CuentaNueva_SigueElTemaDelDispositivo()
    {
        Usuario? creado = null;
        var repo = new Mock<IUserRepository>();
        repo.Setup(r => r.GetByEmailAsync("nueva@sportify.com")).ReturnsAsync((Usuario?)null);
        repo.Setup(r => r.CreateAsync(It.IsAny<Usuario>(), "MIEMBRO"))
            .ReturnsAsync((Usuario u, string _) =>
            {
                u.Id = 30;
                creado = u;
                return u;
            });

        var dto = await new UserService(repo.Object).CreateAsync(new CreateUserDto
        {
            Nombre = "Nueva",
            Apellido = "Cuenta",
            Correo = "nueva@sportify.com",
            Contrasena = "Password2026!",
            RolNombre = "MIEMBRO"
        });

        Assert.Equal("system", creado?.PreferenciaTema);
        Assert.Equal("system", dto.PreferenciaTema);
    }

    [Theory]
    [InlineData("system", "system")]
    [InlineData("light", "light")]
    public async Task UpdateThemePreferenceAsync_GuardaElTemaElegido(string elegido, string guardado)
    {
        var usuario = new Usuario { Id = 4, PreferenciaTema = "dark" };
        var repo = new Mock<IMemberProfileRepository>();
        repo.Setup(r => r.GetUserByIdAsync(4)).ReturnsAsync(usuario);

        var actualizado = await new MemberProfileService(repo.Object, Mock.Of<IUserRepository>()).UpdateThemePreferenceAsync(4, elegido);

        Assert.True(actualizado);
        Assert.Equal(guardado, usuario.PreferenciaTema);
        repo.Verify(r => r.UpdateUserAsync(usuario), Times.Once);
    }

    [Fact]
    public void LaColumnaNaceSegunElSistema()
    {
        // Program.cs pasa a "system" las cuentas en oscuro de las bases donde la columna no tiene este valor inicial
        using var context = new SportifyDbContext(
            new DbContextOptionsBuilder<SportifyDbContext>().UseMySQL("Server=localhost;Database=sin_conexion").Options);

        var columna = context.Model.FindEntityType(typeof(Usuario))!.FindProperty(nameof(Usuario.PreferenciaTema))!;

        Assert.Equal("system", columna.GetDefaultValue());
        Assert.Equal(20, columna.GetMaxLength());
    }

    [Fact]
    public async Task GetProfileAsync_CuentaExistenteConservaSuTema()
    {
        var repo = new Mock<IMemberProfileRepository>();
        repo.Setup(r => r.GetUserByIdAsync(4)).ReturnsAsync(new Usuario { Id = 4, Nombre = "Mario", PreferenciaTema = "dark" });

        var perfil = await new MemberProfileService(repo.Object, Mock.Of<IUserRepository>()).GetProfileAsync(4);

        Assert.Equal("dark", perfil?.PreferenciaTema);
    }
}
