using Moq;
using Sportify.Application.DTOs.Users;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;

namespace Sportify.Tests.Services;

public class CategoryAssignmentRulesTests
{
    private static readonly Sede Escuela = new() { Id = 1, Nombre = "ESCUELA" };
    private static readonly Sede Club = new() { Id = 2, Nombre = "CLUB" };

    private static Usuario BuildUser(int id, string role, Sede? sede) => new()
    {
        Id = id,
        Nombre = "Usuario",
        Apellido = role,
        SedeId = sede?.Id,
        Sede = sede,
        UsuarioRoles = new List<UsuarioRol> { new() { Rol = new Rol { Nombre = role } } }
    };

    private static Mock<IUserRepository> BuildRepo(Usuario usuario)
    {
        var repo = new Mock<IUserRepository>();
        repo.Setup(r => r.GetByIdAsync(usuario.Id)).ReturnsAsync(usuario);
        repo.Setup(r => r.GetSedeByIdAsync(1)).ReturnsAsync(Escuela);
        repo.Setup(r => r.GetSedeByIdAsync(2)).ReturnsAsync(Club);
        return repo;
    }

    [Theory]
    [InlineData("ADMIN")]
    [InlineData("CONTADOR")]
    [InlineData("ENTRENADOR")]
    public async Task AssignCategoryAsync_UsuarioDelPersonal_SeRechazaSinGuardar(string role)
    {
        var usuario = BuildUser(1, role, Escuela);
        var repo = BuildRepo(usuario);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new UserService(repo.Object).AssignCategoryAsync(1, new AssignCategoryDto { Categoria = "MAYORES" }));
        repo.Verify(r => r.UpdateAsync(It.IsAny<Usuario>()), Times.Never);
    }

    [Fact]
    public async Task PromoteToClubAsync_UsuarioDelPersonal_SeRechazaSinGuardar()
    {
        var usuario = BuildUser(2, "CONTADOR", Escuela);
        var repo = BuildRepo(usuario);

        await Assert.ThrowsAsync<InvalidOperationException>(() => new UserService(repo.Object).PromoteToClubAsync(2));
        repo.Verify(r => r.UpdateAsync(It.IsAny<Usuario>()), Times.Never);
    }

    [Fact]
    public async Task AssignCategoryAsync_SedeInexistente_DevuelveErrorDeValidacionEnLugarDeUn500()
    {
        var usuario = BuildUser(4, "MIEMBRO", Escuela);
        var repo = BuildRepo(usuario);

        var ex = await Assert.ThrowsAsync<ArgumentException>(() =>
            new UserService(repo.Object).AssignCategoryAsync(4, new AssignCategoryDto { Categoria = "MENORES", SedeId = 999 }));
        Assert.Contains("999", ex.Message);
        repo.Verify(r => r.UpdateAsync(It.IsAny<Usuario>()), Times.Never);
    }

    [Fact]
    public async Task AssignCategoryAsync_CategoriaDeClubEnSedeEscuela_SeRechaza()
    {
        var usuario = BuildUser(4, "MIEMBRO", Escuela);
        var repo = BuildRepo(usuario);
        var service = new UserService(repo.Object);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.AssignCategoryAsync(4, new AssignCategoryDto { Categoria = "MENORES", SedeId = 1 }));
        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.AssignCategoryAsync(4, new AssignCategoryDto { Categoria = "MENORES" }));
        repo.Verify(r => r.UpdateAsync(It.IsAny<Usuario>()), Times.Never);
    }

    [Fact]
    public async Task AssignCategoryAsync_EligiendoLaModalidadClub_MueveAlDeportistaALaSedeClub()
    {
        var usuario = BuildUser(4, "MIEMBRO", Escuela);
        var repo = BuildRepo(usuario);

        var dto = await new UserService(repo.Object).AssignCategoryAsync(4, new AssignCategoryDto { Categoria = "menores", SedeId = 2 });

        Assert.Equal(2, dto.SedeId);
        Assert.Equal("CLUB", dto.Modalidad);
        Assert.Equal("MENORES", dto.Categoria);
        Assert.Same(Club, usuario.Sede);
        repo.Verify(r => r.UpdateAsync(usuario), Times.Once);
    }

    [Fact]
    public async Task UpdateAsync_SedeInexistente_SeRechazaSinGuardar()
    {
        var usuario = BuildUser(4, "MIEMBRO", Escuela);
        usuario.Correo = "miembro@sportify.com";
        var repo = BuildRepo(usuario);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            new UserService(repo.Object).UpdateAsync(4, new UpdateUserDto
            {
                Nombre = "Mario",
                Apellido = "Miembro",
                Correo = "miembro@sportify.com",
                SedeId = 999
            }));
        repo.Verify(r => r.UpdateAsync(It.IsAny<Usuario>()), Times.Never);
    }
}
