using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Sportify.Api.Controllers;
using Sportify.Application.DTOs.Payments;
using Sportify.Application.Exceptions;
using Sportify.Application.Interfaces;
using Sportify.Domain.Enums;

namespace Sportify.Tests.Services;

/// <summary>
/// POST /api/payments/manual-with-receipt: el deportista paga a su nombre sin indicar UsuarioId; el personal
/// debe indicar el titular.
/// </summary>
public class PaymentReceiptUploadControllerTests
{
    private static PaymentsController BuildController(Mock<IPaymentService> service, int userIdFromToken, string role) =>
        new(service.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                    {
                        new Claim(ClaimTypes.NameIdentifier, userIdFromToken.ToString()),
                        new Claim(ClaimTypes.Role, role)
                    }, "TestAuth"))
                }
            }
        };

    private static ManualPaymentWithReceiptDto BuildDto(int usuarioId) => new()
    {
        UsuarioId = usuarioId,
        MembresiaId = 3,
        TipoPago = TipoPago.ABONO_PARCIAL,
        MontoCOP = 20000m,
        Archivo = new FormFile(new MemoryStream([0x89, 0x50, 0x4E, 0x47]), 0, 4, "Archivo", "soporte.png")
    };

    private static Mock<IPaymentService> ServiceThatAccepts()
    {
        var service = new Mock<IPaymentService>();
        service
            .Setup(s => s.ManualWithReceiptAsync(It.IsAny<ManualPaymentWithReceiptDto>()))
            .ReturnsAsync(new PaymentReceiptResponseDto { Message = "Comprobante subido exitosamente y pago en estado PENDIENTE." });
        return service;
    }

    [Fact]
    public void ElModeloNoExigeUsuarioId_PorqueElDeportistaLoTomaDeLaSesion()
    {
        var dto = BuildDto(usuarioId: 0);
        var errors = new List<ValidationResult>();

        Validator.TryValidateObject(dto, new ValidationContext(dto), errors, validateAllProperties: true);

        Assert.DoesNotContain(errors, e => e.MemberNames.Contains(nameof(ManualPaymentWithReceiptDto.UsuarioId)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public async Task Miembro_PagaASuNombre_ConOSinUsuarioIdEnElFormulario(int usuarioIdEnviado)
    {
        var service = ServiceThatAccepts();
        var controller = BuildController(service, userIdFromToken: 4, role: "MIEMBRO");

        var result = await controller.ManualWithReceipt(BuildDto(usuarioIdEnviado));

        Assert.IsType<OkObjectResult>(result);
        service.Verify(s => s.ManualWithReceiptAsync(It.Is<ManualPaymentWithReceiptDto>(d => d.UsuarioId == 4)), Times.Once);
    }

    [Theory]
    [InlineData("CONTADOR")]
    [InlineData("ADMIN")]
    public async Task Personal_SinUsuarioId_Responde400SinRegistrarElPago(string role)
    {
        var service = ServiceThatAccepts();
        var controller = BuildController(service, userIdFromToken: 2, role: role);

        var result = await controller.ManualWithReceipt(BuildDto(usuarioId: 0));

        var bad = Assert.IsType<BadRequestObjectResult>(result);
        var problem = Assert.IsType<ValidationProblemDetails>(bad.Value);
        Assert.Contains(nameof(ManualPaymentWithReceiptDto.UsuarioId), problem.Errors.Keys);
        service.Verify(s => s.ManualWithReceiptAsync(It.IsAny<ManualPaymentWithReceiptDto>()), Times.Never);
    }

    [Fact]
    public async Task LosRechazosDelServicioLosRespondeElManejadorGlobal()
    {
        // Antes el controlador respondía Forbid(mensaje), que toma el mensaje como un esquema de autenticación: 500
        var service = new Mock<IPaymentService>();
        service.Setup(s => s.ManualWithReceiptAsync(It.IsAny<ManualPaymentWithReceiptDto>()))
            .ThrowsAsync(new ForbiddenAccessException("Esa membresía es de otro deportista."));
        var controller = BuildController(service, userIdFromToken: 4, role: "MIEMBRO");

        await Assert.ThrowsAsync<ForbiddenAccessException>(() => controller.ManualWithReceipt(BuildDto(usuarioId: 4)));
    }

    [Fact]
    public async Task Personal_ConUsuarioId_RegistraElPagoDeEseDeportista()
    {
        var service = ServiceThatAccepts();
        var controller = BuildController(service, userIdFromToken: 2, role: "CONTADOR");

        var result = await controller.ManualWithReceipt(BuildDto(usuarioId: 4));

        Assert.IsType<OkObjectResult>(result);
        service.Verify(s => s.ManualWithReceiptAsync(It.Is<ManualPaymentWithReceiptDto>(d => d.UsuarioId == 4)), Times.Once);
    }
}
