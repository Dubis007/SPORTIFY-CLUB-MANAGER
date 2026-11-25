using System.ComponentModel.DataAnnotations;
using Sportify.Api.Controllers;
using Sportify.Application.DTOs;
using Sportify.Application.DTOs.Auth;
using Sportify.Application.DTOs.Users;

namespace Sportify.Tests.Services;

public class PasswordLimitsTests
{
    public static TheoryData<int, bool> Largos => new()
    {
        { 1, false },
        { 7, false },
        { 8, true },
        { 72, true },
        { 73, false }
    };

    [Theory]
    [MemberData(nameof(Largos))]
    public void ContrasenaNueva_ExigeElMismoLargoAlCrearCambiarYRestablecer(int largo, bool valida)
    {
        var clave = new string('x', largo);
        object[] datos =
        [
            new CreateUserDto { Nombre = "N", Apellido = "A", Correo = "n@sportify.com", RolNombre = "MIEMBRO", Contrasena = clave },
            new ChangePasswordRequest { CurrentPassword = "Actual2026!", NewPassword = clave },
            new ResetPasswordDto { Correo = "n@sportify.com", Pin = "123456", NuevaContrasena = clave, ConfirmarContrasena = clave }
        ];

        Assert.All(datos, d =>
        {
            var errores = new List<ValidationResult>();
            Assert.Equal(valida, Validator.TryValidateObject(d, new ValidationContext(d), errores, true));
            if (!valida)
                Assert.Equal(PasswordLimits.Message, Assert.Single(errores).ErrorMessage);
        });
    }

    [Fact]
    public void LaMasLargaPermitida_SirveParaEntrarAunqueOcupeMasDe72Bytes()
    {
        var clave = new string('ñ', PasswordLimits.Max);

        Assert.True(BCrypt.Net.BCrypt.Verify(clave, BCrypt.Net.BCrypt.HashPassword(clave, 4)));
    }
}
