using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Sportify.Api.Controllers;
using Sportify.Application.DTOs.Users;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;

namespace Sportify.Tests.Services;

public class UserListVisibilityTests
{
    private static Usuario BuildUser(int id, string role) => new()
    {
        Id = id,
        Nombre = $"Usuario{id}",
        Apellido = role,
        Correo = $"u{id}@sportify.com",
        NumeroDocumento = $"10{id:D6}",
        UsuarioRoles = new List<UsuarioRol> { new() { Rol = new Rol { Nombre = role } } }
    };

    private static UsersController BuildController(Mock<IUserService> service, string role) =>
        new(service.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                    {
                        new Claim(ClaimTypes.NameIdentifier, "3"),
                        new Claim(ClaimTypes.Role, role)
                    }, "TestAuth"))
                }
            }
        };

    [Fact]
    public async Task GetAllAsync_SoloMiembros_DejaFueraAlPersonalDelClub()
    {
        var repo = new Mock<IUserRepository>();
        repo.Setup(r => r.GetAllAsync()).ReturnsAsync(new List<Usuario>
        {
            BuildUser(1, "ADMIN"),
            BuildUser(2, "CONTADOR"),
            BuildUser(3, "ENTRENADOR"),
            BuildUser(4, "MIEMBRO"),
            BuildUser(5, "MIEMBRO")
        });

        var service = new UserService(repo.Object);

        var miembros = (await service.GetAllAsync(soloMiembros: true)).ToList();
        var todos = (await service.GetAllAsync()).ToList();

        Assert.Equal(new[] { 4, 5 }, miembros.Select(u => u.Id));
        Assert.Equal(5, todos.Count);
    }

    [Theory]
    [InlineData("ENTRENADOR", true)]
    [InlineData("CONTADOR", true)]
    [InlineData("ADMIN", false)]
    [InlineData("Admin", false)]
    public async Task GetAll_SoloElAdminRecibeAlPersonal(string role, bool expectedSoloMiembros)
    {
        var service = new Mock<IUserService>();
        service.Setup(s => s.GetAllAsync(null, null, null, It.IsAny<bool>()))
            .ReturnsAsync(new List<UserDto>());

        var result = await BuildController(service, role).GetAll();

        Assert.IsType<OkObjectResult>(result);
        service.Verify(s => s.GetAllAsync(null, null, null, expectedSoloMiembros), Times.Once);
    }
}
