using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Sportify.Api.Controllers;
using Sportify.Api.Errors;
using Sportify.Application.DTOs.Locations;
using Sportify.Application.DTOs.Memberships;
using Sportify.Application.DTOs.Payments;
using Sportify.Application.Interfaces;

namespace Sportify.Tests.Services;

/// <summary>Los errores que responden los controladores son ProblemDetails con título en español y el motivo en detail.</summary>
public class ApiProblemsTests
{
    private static ControllerContext ContextFor(string path, ClaimsPrincipal? user = null)
    {
        var httpContext = new DefaultHttpContext { User = user ?? new ClaimsPrincipal(new ClaimsIdentity()) };
        httpContext.Request.Path = path;
        return new ControllerContext { HttpContext = httpContext };
    }

    [Theory]
    [InlineData(StatusCodes.Status400BadRequest, "Solicitud inválida")]
    [InlineData(StatusCodes.Status401Unauthorized, "Acceso no autorizado")]
    [InlineData(StatusCodes.Status403Forbidden, "Acceso denegado")]
    [InlineData(StatusCodes.Status404NotFound, "Recurso no encontrado")]
    [InlineData(StatusCodes.Status409Conflict, "Registro repetido")]
    [InlineData(StatusCodes.Status500InternalServerError, "Error interno del servidor")]
    public void TitleFor_DaElMismoTituloQueElManejadorGlobal(int status, string title)
    {
        Assert.Equal(title, ApiProblems.TitleFor(status));
    }

    [Fact]
    public async Task SedeInexistente_Responde404ConElMotivo()
    {
        var service = new Mock<ILocationService>();
        service.Setup(s => s.UpdateAsync(77, It.IsAny<SaveLocationDto>())).ReturnsAsync((LocationDto?)null);
        var controller = new LocationsController(service.Object) { ControllerContext = ContextFor("/api/locations/77") };

        var result = Assert.IsType<NotFoundObjectResult>(await controller.Update(77, new SaveLocationDto()));

        var problem = Assert.IsType<ProblemDetails>(result.Value);
        Assert.Equal(404, problem.Status);
        Assert.Equal("Recurso no encontrado", problem.Title);
        Assert.Equal("Sede no encontrada.", problem.Detail);
        Assert.Equal("/api/locations/77", problem.Instance);
    }

    [Fact]
    public async Task MembresiaConReglaIncumplida_Responde400ConElMensajeDelServicio()
    {
        var service = new Mock<IMembershipService>();
        service.Setup(s => s.CreateMembershipAsync(It.IsAny<CreateMembershipDto>()))
            .ThrowsAsync(new InvalidOperationException("El miembro ya tiene una membresía activa."));
        var controller = new MembershipsController(service.Object) { ControllerContext = ContextFor("/api/memberships") };

        var result = Assert.IsType<BadRequestObjectResult>(await controller.Create(new CreateMembershipDto()));

        var problem = Assert.IsType<ProblemDetails>(result.Value);
        Assert.Equal("Solicitud inválida", problem.Title);
        Assert.Equal("El miembro ya tiene una membresía activa.", problem.Detail);
    }

    [Fact]
    public async Task SesionSinUsuario_Responde401ConExplicacion()
    {
        var service = new Mock<IPaymentService>();
        var controller = new PaymentsController(service.Object) { ControllerContext = ContextFor("/api/payments") };

        var result = Assert.IsType<UnauthorizedObjectResult>(await controller.Create(new CreatePaymentDto()));

        var problem = Assert.IsType<ProblemDetails>(result.Value);
        Assert.Equal(401, problem.Status);
        Assert.Equal("Acceso no autorizado", problem.Title);
        Assert.Equal(ApiProblems.SessionWithoutUser, problem.Detail);
        service.VerifyNoOtherCalls();
    }
}
