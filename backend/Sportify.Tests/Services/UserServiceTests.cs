using System.ComponentModel.DataAnnotations;
using Moq;
using Sportify.Application.DTOs.Users;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;

namespace Sportify.Tests.Services;

public class UserServiceTests
{
    [Fact]
    public async Task CreateAsync_UniqueEmail_HashesPasswordAndMapsSedeRolesAndBirthDate()
    {
        var birthDate = new DateTime(2004, 11, 10, 0, 0, 0, DateTimeKind.Utc);
        var mockRepo = new Mock<IUserRepository>();
        mockRepo.Setup(r => r.GetByEmailAsync("nuevo@sportify.com")).ReturnsAsync((Usuario?)null);
        mockRepo.Setup(r => r.GetSedeByIdAsync(1)).ReturnsAsync(new Sede { Id = 1, Nombre = "Sede Norte" });
        mockRepo.Setup(r => r.CreateAsync(It.IsAny<Usuario>(), "ENTRENADOR"))
            .ReturnsAsync((Usuario u, string _) =>
            {
                u.Id = 15;
                u.Sede = new Sede { Id = 1, Nombre = "Sede Norte" };
                u.UsuarioRoles = new List<UsuarioRol>
                {
                    new() { Rol = new Rol { Nombre = "ENTRENADOR" } }
                };
                return u;
            });

        var service = new UserService(mockRepo.Object);
        var dto = await service.CreateAsync(new CreateUserDto
        {
            Nombre = "Pedro",
            Apellido = "Pérez",
            Correo = "nuevo@sportify.com",
            Contrasena = "Password2026!",
            RolNombre = "ENTRENADOR",
            SedeId = 1,
            FechaNacimiento = birthDate
        });

        Assert.Equal("nuevo@sportify.com", dto.Correo);
        Assert.Equal(1, dto.SedeId);
        Assert.Equal("Sede Norte", dto.SedeNombre);
        Assert.Equal(birthDate.Date, dto.FechaNacimiento);
        Assert.Contains("ENTRENADOR", dto.Roles);
    }

    [Fact]
    public async Task CreateAsync_DuplicateEmail_ThrowsInvalidOperationException()
    {
        var mockRepo = new Mock<IUserRepository>();
        mockRepo.Setup(r => r.GetByEmailAsync("duplicado@sportify.com"))
            .ReturnsAsync(new Usuario { Id = 2, Correo = "duplicado@sportify.com" });

        var service = new UserService(mockRepo.Object);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateAsync(new CreateUserDto
            {
                Nombre = "Test",
                Apellido = "Dup",
                Correo = "duplicado@sportify.com",
                Contrasena = "Password2026!",
                RolNombre = "MIEMBRO"
            }));
    }

    [Theory]
    [InlineData("SUPERUSUARIO")]
    [InlineData("Administrador")]
    [InlineData(" ")]
    public async Task RolQueNoExiste_SeRechazaSinGuardar(string rol)
    {
        var mario = new Usuario { Id = 4, Nombre = "Mario", Apellido = "Miembro", Correo = "miembro@sportify.com" };
        var repo = new Mock<IUserRepository>();
        repo.Setup(r => r.GetByIdAsync(4)).ReturnsAsync(mario);
        var service = new UserService(repo.Object);

        await Assert.ThrowsAsync<ArgumentException>(() => service.CreateAsync(new CreateUserDto
        {
            Nombre = "Nueva",
            Apellido = "Cuenta",
            Correo = "nueva@sportify.com",
            Contrasena = "Password2026!",
            RolNombre = rol
        }));
        repo.Verify(r => r.CreateAsync(It.IsAny<Usuario>(), It.IsAny<string>()), Times.Never);

        // Al editar, sin rol (nulo o en blanco) se conserva el que tiene
        if (string.IsNullOrWhiteSpace(rol))
            return;

        await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateAsync(4, new UpdateUserDto
        {
            Nombre = "Mario",
            Apellido = "Miembro",
            Correo = "miembro@sportify.com",
            RolNombre = rol
        }));
        repo.Verify(r => r.UpdateAsync(It.IsAny<Usuario>()), Times.Never);
        repo.Verify(r => r.UpdateRoleAsync(It.IsAny<int>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Rol_SeGuardaConSuNombreOficial()
    {
        var mario = new Usuario { Id = 4, Nombre = "Mario", Apellido = "Miembro", Correo = "miembro@sportify.com" };
        var repo = new Mock<IUserRepository>();
        repo.Setup(r => r.GetByIdAsync(4)).ReturnsAsync(mario);

        await new UserService(repo.Object).UpdateAsync(4, new UpdateUserDto
        {
            Nombre = "Mario",
            Apellido = "Miembro",
            Correo = "miembro@sportify.com",
            RolNombre = " entrenador "
        });

        repo.Verify(r => r.UpdateRoleAsync(4, "ENTRENADOR"), Times.Once);
    }

    private static UpdateUserDto ComoContador => new()
    {
        Nombre = "Admin",
        Apellido = "Sportify",
        Correo = "admin@sportify.com",
        RolNombre = "CONTADOR"
    };

    private static (Usuario Admin, Mock<IUserRepository> Repo) ClubConAdmin(bool hayOtro, bool activo = true)
    {
        var admin = new Usuario
        {
            Id = 1,
            Nombre = "Admin",
            Apellido = "Sportify",
            Correo = "admin@sportify.com",
            Activo = activo,
            UsuarioRoles = [new UsuarioRol { Rol = new Rol { Nombre = "ADMIN" } }]
        };
        var repo = new Mock<IUserRepository>();
        repo.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(admin);
        repo.Setup(r => r.HasOtherActiveAdminAsync(1)).ReturnsAsync(hayOtro);
        return (admin, repo);
    }

    [Fact]
    public async Task UnicoAdministrador_NoSePuedeDesactivarBorrarNiCambiarDeRol()
    {
        var (admin, repo) = ClubConAdmin(hayOtro: false);
        var service = new UserService(repo.Object);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SetStatusAsync(1, false));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.DeleteAsync(1));
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateAsync(1, ComoContador));

        Assert.Contains("único administrador activo", ex.Message);
        Assert.True(admin.Activo);
        repo.Verify(r => r.UpdateAsync(It.IsAny<Usuario>()), Times.Never);
        repo.Verify(r => r.DeleteAsync(It.IsAny<int>()), Times.Never);
        repo.Verify(r => r.UpdateRoleAsync(It.IsAny<int>(), It.IsAny<string>()), Times.Never);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task Administrador_SePuedeRetirarSiHayOtroOSiYaEstabaInactivo(bool hayOtro, bool activo)
    {
        var (admin, repo) = ClubConAdmin(hayOtro, activo);
        var service = new UserService(repo.Object);

        await service.UpdateAsync(1, ComoContador);
        await service.SetStatusAsync(1, false);
        await service.DeleteAsync(1);

        Assert.False(admin.Activo);
        repo.Verify(r => r.UpdateRoleAsync(1, "CONTADOR"), Times.Once);
        repo.Verify(r => r.DeleteAsync(1), Times.Once);
    }

    [Fact]
    public async Task UnicoAdministrador_PuedeEditarSusDatosSinCambiarDeRol()
    {
        var (admin, repo) = ClubConAdmin(hayOtro: false);

        await new UserService(repo.Object).UpdateAsync(1, new UpdateUserDto
        {
            Nombre = "Administración",
            Apellido = "Sportify",
            Correo = "admin@sportify.com",
            RolNombre = "ADMIN"
        });

        Assert.Equal("Administración", admin.Nombre);
    }

    [Fact]
    public void CorreoDemasiadoLargo_NoPasaLaValidacion()
    {
        // La columna tiene 256: MySQL lo recortaba o respondía con un error interno
        var largo = new string('a', 245) + "@sportify.com";
        foreach (var (correo, valido) in new[] { (largo[2..], true), (largo, false) })
        {
            object[] datos =
            [
                new CreateUserDto { Nombre = "N", Apellido = "A", Correo = correo, Contrasena = "Password2026!", RolNombre = "MIEMBRO" },
                new UpdateUserDto { Nombre = "N", Apellido = "A", Correo = correo }
            ];
            Assert.All(datos, d => Assert.Equal(valido, Validator.TryValidateObject(d, new ValidationContext(d), null, true)));
        }
    }

    [Fact]
    public async Task SetStatusAsync_ExistingUser_UpdatesActiveFlag()
    {
        var user = new Usuario { Id = 7, Nombre = "Mario", Activo = true };
        var mockRepo = new Mock<IUserRepository>();
        mockRepo.Setup(r => r.GetByIdAsync(7)).ReturnsAsync(user);

        var service = new UserService(mockRepo.Object);
        await service.SetStatusAsync(7, false);

        Assert.False(user.Activo);
        mockRepo.Verify(r => r.UpdateAsync(user), Times.Once);
    }

    [Fact]
    public async Task GetUpcomingBirthdaysAsync_HandlesTodayYearWrapLeapYearAndExcludesInactive()
    {
        var refDate = new DateTime(2026, 12, 28, 0, 0, 0, DateTimeKind.Utc);
        var mockRepo = new Mock<IUserRepository>();
        mockRepo.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<Usuario>
        {
            new()
            {
                Id = 1,
                Nombre = "Mario",
                Apellido = "Hoy",
                Activo = true,
                FechaNacimiento = new DateTime(2005, 12, 28)
            },
            new()
            {
                Id = 2,
                Nombre = "Camila",
                Apellido = "Enero",
                Activo = true,
                FechaNacimiento = new DateTime(2008, 1, 3)
            },
            new()
            {
                Id = 3,
                Nombre = "Bisiesto",
                Apellido = "Febrero",
                Activo = true,
                FechaNacimiento = new DateTime(2004, 2, 29)
            },
            new()
            {
                Id = 4,
                Nombre = "Inactivo",
                Apellido = "Excluido",
                Activo = false,
                FechaNacimiento = new DateTime(2000, 12, 29)
            },
            new()
            {
                Id = 5,
                Nombre = "Sin",
                Apellido = "Fecha",
                Activo = true,
                FechaNacimiento = null
            }
        });

        var service = new UserService(mockRepo.Object);
        var upcoming30 = (await service.GetUpcomingBirthdaysAsync(30, refDate)).ToList();

        Assert.Equal(2, upcoming30.Count);
        Assert.Equal("Mario Hoy", upcoming30[0].NombreCompleto);
        Assert.Equal(0, upcoming30[0].DiasFaltantes);
        Assert.Equal("Camila Enero", upcoming30[1].NombreCompleto);
        Assert.Equal(6, upcoming30[1].DiasFaltantes);

        var fullYear = (await service.GetUpcomingBirthdaysAsync(366, refDate)).ToList();
        Assert.Equal(3, fullYear.Count);
        var leap = fullYear.Single(b => b.UsuarioId == 3);
        Assert.Equal(new DateTime(2027, 2, 28, 0, 0, 0, DateTimeKind.Utc), leap.ProximaFecha);
    }
}
