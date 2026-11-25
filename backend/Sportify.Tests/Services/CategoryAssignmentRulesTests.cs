using Moq;
using Sportify.Application.DTOs.Users;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;
using Sportify.Domain.Time;

namespace Sportify.Tests.Services;

public class CategoryAssignmentRulesTests
{
    private static readonly Sede Escuela = new() { Id = 1, Nombre = "ESCUELA" };
    private static readonly Sede Club = new() { Id = 2, Nombre = "CLUB" };
    private static readonly Sede Cerrada = new() { Id = 3, Nombre = "CLUB Cerrada", Activo = false };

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

    [Fact]
    public async Task UnaSedeInactiva_NoSeAsignaPeroSeConserva()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => CrearAsync("MIEMBRO", 3, null));

        var enEscuela = BuildUser(30, "MIEMBRO", Escuela);
        var repo = BuildRepo(enEscuela);
        repo.Setup(r => r.GetSedeByIdAsync(3)).ReturnsAsync(Cerrada);
        var service = new UserService(repo.Object);
        var cambio = new UpdateUserDto { Nombre = "Usuario", Apellido = "Nuevo", Correo = "u@sportify.com", SedeId = 3 };
        var categoria = new AssignCategoryDto { Categoria = "MAYORES", SedeId = 3 };

        await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateAsync(30, cambio));
        await Assert.ThrowsAsync<ArgumentException>(() => service.AssignCategoryAsync(30, categoria));
        Assert.Equal(1, enEscuela.SedeId);

        var enCerrada = BuildUser(31, "MIEMBRO", Cerrada);
        repo.Setup(r => r.GetByIdAsync(31)).ReturnsAsync(enCerrada);
        await service.UpdateAsync(31, cambio);
        await service.AssignCategoryAsync(31, categoria);
        Assert.Equal("Nuevo", enCerrada.Apellido);
        Assert.Equal("MAYORES", enCerrada.Categoria);
        Assert.Equal(3, enCerrada.SedeId);
    }

    private static async Task<UserDto> CrearAsync(string rol, int sedeId, DateTime? nacimiento, string? categoria = null)
    {
        var repo = new Mock<IUserRepository>();
        repo.Setup(r => r.GetSedeByIdAsync(1)).ReturnsAsync(Escuela);
        repo.Setup(r => r.GetSedeByIdAsync(2)).ReturnsAsync(Club);
        repo.Setup(r => r.GetSedeByIdAsync(3)).ReturnsAsync(Cerrada);
        repo.Setup(r => r.CreateAsync(It.IsAny<Usuario>(), It.IsAny<string>()))
            .Callback((Usuario u, string r) =>
            {
                u.UsuarioRoles = [new UsuarioRol { Rol = new Rol { Nombre = r } }];
                u.Sede = u.SedeId == 2 ? Club : Escuela;
            })
            .ReturnsAsync((Usuario u, string _) => u);

        return await new UserService(repo.Object).CreateAsync(new CreateUserDto
        {
            Nombre = "Nueva",
            Apellido = "Cuenta",
            Correo = "nueva@sportify.com",
            Contrasena = "Password2026!",
            RolNombre = rol,
            SedeId = sedeId,
            Categoria = categoria,
            FechaNacimiento = nacimiento
        });
    }

    [Fact]
    public async Task CreateAsync_SinCategoria_LaDeClubSaleDeLaEdadYLaDeEscuelaEsPrincipiante()
    {
        var de13 = await CrearAsync("MIEMBRO", sedeId: 2, ColombiaClock.Today.AddYears(-13));
        var de26 = await CrearAsync("MIEMBRO", sedeId: 2, ColombiaClock.Today.AddYears(-26));
        var deEscuela = await CrearAsync("MIEMBRO", sedeId: 1, ColombiaClock.Today.AddYears(-13));
        var elegida = await CrearAsync("MIEMBRO", sedeId: 2, ColombiaClock.Today.AddYears(-9), "TRANSICION");

        Assert.Equal(("TRANSICION", false), (de13.Categoria, de13.CategoriaAsignadaManualmente));
        Assert.Equal(("MAYORES", false), (de26.Categoria, de26.CategoriaAsignadaManualmente));
        Assert.Equal(("PRINCIPIANTE", false), (deEscuela.Categoria, deEscuela.CategoriaAsignadaManualmente));
        Assert.Equal(("TRANSICION", true), (elegida.Categoria, elegida.CategoriaAsignadaManualmente));
    }

    [Theory]
    [InlineData("ADMIN")]
    [InlineData("CONTADOR")]
    [InlineData("ENTRENADOR")]
    public async Task CreateAsync_PersonalDelClub_NoLlevaCategoria(string rol)
    {
        var cuenta = await CrearAsync(rol, sedeId: 2, ColombiaClock.Today.AddYears(-30), "MENORES");

        Assert.Null(cuenta.Categoria);
        Assert.False(cuenta.CategoriaAsignadaManualmente);
        Assert.Equal("CLUB", cuenta.Modalidad);
    }

    private static UpdateUserDto Edicion(string? categoria = null, int? sedeId = null, string? rol = null) => new()
    {
        Nombre = "Usuario",
        Apellido = "Editado",
        Correo = "usuario@sportify.com",
        Categoria = categoria,
        SedeId = sedeId,
        RolNombre = rol
    };

    private static Usuario Deportista(Sede sede, string categoria, bool manual)
    {
        var usuario = BuildUser(4, "MIEMBRO", sede);
        usuario.Correo = "usuario@sportify.com";
        usuario.Categoria = categoria;
        usuario.CategoriaAsignadaManualmente = manual;
        usuario.FechaNacimiento = ColombiaClock.Today.AddYears(-13); // TRANSICION en CLUB
        return usuario;
    }

    [Theory]
    // Sin tocar la categoría: la asignada a mano se conserva y la automática se recalcula
    [InlineData("MAYORES", true, null, "MAYORES", true)]
    [InlineData("MENORES", false, null, "TRANSICION", false)]
    // Vacía: vuelve a ser automática, que es como se corrigen las cuentas que quedaron en MENORES
    [InlineData("MENORES", true, "", "TRANSICION", false)]
    [InlineData("MENORES", false, "JUVENIL", "JUVENIL", true)]
    public async Task UpdateAsync_EnClub_RespetaLaManualYRecalculaLaAutomatica(
        string guardada, bool manual, string? enviada, string esperada, bool quedaManual)
    {
        var usuario = Deportista(Club, guardada, manual);

        await new UserService(BuildRepo(usuario).Object).UpdateAsync(4, Edicion(enviada));

        Assert.Equal((esperada, quedaManual), (usuario.Categoria, usuario.CategoriaAsignadaManualmente));
    }

    [Fact]
    public async Task UpdateAsync_AlCambiarDeModalidad_NoConservaLaCategoriaDeLaOtra()
    {
        var haciaClub = Deportista(Escuela, "INTERMEDIO", manual: true);
        await new UserService(BuildRepo(haciaClub).Object).UpdateAsync(4, Edicion(sedeId: 2));

        var haciaEscuela = Deportista(Club, "JUVENIL", manual: true);
        await new UserService(BuildRepo(haciaEscuela).Object).UpdateAsync(4, Edicion(sedeId: 1));

        Assert.Equal(("TRANSICION", false), (haciaClub.Categoria, haciaClub.CategoriaAsignadaManualmente));
        Assert.Equal(("PRINCIPIANTE", false), (haciaEscuela.Categoria, haciaEscuela.CategoriaAsignadaManualmente));
    }

    [Fact]
    public async Task UpdateAsync_AlPasarAlPersonal_RetiraLaCategoria_YAlVolverLaCalcula()
    {
        var usuario = Deportista(Club, "TRANSICION", manual: true);
        var service = new UserService(BuildRepo(usuario).Object);

        await service.UpdateAsync(4, Edicion(rol: "ENTRENADOR"));
        Assert.Null(usuario.Categoria);

        await service.UpdateAsync(4, Edicion(rol: "MIEMBRO"));
        Assert.Equal("TRANSICION", usuario.Categoria);
    }

    [Fact]
    public async Task GetByIdAsync_PersonalConCategoriaGuardadaDeAntes_NoLaMuestra()
    {
        var entrenadora = BuildUser(6, "ENTRENADOR", Club);
        entrenadora.Categoria = "MENORES";

        Assert.Null((await new UserService(BuildRepo(entrenadora).Object).GetByIdAsync(6))!.Categoria);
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
