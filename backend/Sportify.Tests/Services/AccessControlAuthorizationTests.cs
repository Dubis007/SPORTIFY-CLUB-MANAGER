using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Sportify.Api.Controllers;
using Sportify.Application.Interfaces;

namespace Sportify.Tests.Services;

public class AccessControlAuthorizationTests
{
    [Theory]
    [InlineData(typeof(LocationsController))]
    public void ControladoresExclusivosAdmin_PoseenAtributoAuthorizeRolesAdmin(Type controllerType)
    {
        var attr = controllerType.GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(attr);
        Assert.NotNull(attr.Roles);
        Assert.Contains("ADMIN", attr.Roles, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Admin", attr.Roles);
    }

    [Fact]
    public void Planes_ExigenSesionSinAllowAnonymousYEscrituraSoloAdmin()
    {
        var plansCtrlAttr = typeof(MembershipPlansController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(plansCtrlAttr);

        var getPlansMethod = typeof(MembershipPlansController).GetMethod(nameof(MembershipPlansController.GetAll))!;
        Assert.Null(getPlansMethod.GetCustomAttribute<AllowAnonymousAttribute>());

        foreach (var writeMethod in new[]
        {
            nameof(MembershipPlansController.Create),
            nameof(MembershipPlansController.Update),
            nameof(MembershipPlansController.SetStatus),
            nameof(MembershipPlansController.Delete)
        })
        {
            var attr = typeof(MembershipPlansController).GetMethod(writeMethod)!.GetCustomAttribute<AuthorizeAttribute>();
            Assert.NotNull(attr);
            Assert.NotNull(attr.Roles);
            Assert.Contains("ADMIN", attr.Roles, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("Admin", attr.Roles);
        }

        var memPlansCtrlAttr = typeof(MembershipsController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(memPlansCtrlAttr);
        var memGetPlansMethod = typeof(MembershipsController).GetMethod(nameof(MembershipsController.GetPlans))!;
        Assert.Null(memGetPlansMethod.GetCustomAttribute<AllowAnonymousAttribute>());
    }

    [Theory]
    [InlineData(nameof(DashboardController.GetStats))]
    [InlineData(nameof(DashboardController.GetLiveMetrics))]
    public void DashboardController_LosIngresosDelClub_NoLosVenDeportistasNiEntrenadores(string methodName)
    {
        var roles = typeof(DashboardController).GetMethod(methodName)!.GetCustomAttribute<AuthorizeAttribute>()!.Roles!;

        Assert.Contains("ADMIN", roles);
        Assert.DoesNotContain("MIEMBRO", roles);
        Assert.DoesNotContain("ENTRENADOR", roles);
    }

    [Theory]
    [InlineData(nameof(UsersController.Create))]
    [InlineData(nameof(UsersController.Update))]
    [InlineData(nameof(UsersController.Delete))]
    [InlineData(nameof(UsersController.SetStatus))]
    [InlineData(nameof(UsersController.ResetPassword))]
    public void UsersController_EndpointsCriticos_RequierenRolAdmin(string methodName)
    {
        var method = typeof(UsersController).GetMethod(methodName);
        Assert.NotNull(method);

        var attr = method.GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(attr);
        Assert.NotNull(attr.Roles);
        Assert.Contains("Admin", attr.Roles);
    }

    [Fact]
    public async Task MembershipsController_GetByUser_MiembroConsultandoOtroUsuario_RetornaForbid()
    {
        var serviceMock = new Mock<IMembershipService>();
        var controller = new MembershipsController(serviceMock.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                    {
                        new Claim(ClaimTypes.NameIdentifier, "4"),
                        new Claim(ClaimTypes.Role, "MIEMBRO")
                    }, "TestAuth"))
                }
            }
        };

        var result = await controller.GetByUser(userId: 99);

        var forbidden = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status403Forbidden, forbidden.StatusCode);
        var problem = Assert.IsType<ProblemDetails>(forbidden.Value);
        Assert.Equal("Acceso denegado", problem.Title);
        serviceMock.Verify(s => s.GetMembershipsByUserAsync(It.IsAny<int>()), Times.Never);
    }
}
