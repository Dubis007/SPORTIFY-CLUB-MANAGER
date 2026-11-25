using Moq;
using Sportify.Application.DTOs.Auth;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;

namespace Sportify.Tests.Services;

public class AuthServiceTests
{
    [Fact]
    public async Task LoginAsync_ValidCredentials_ReturnsTokenAndUserRole()
    {
        var passwordHash = BCrypt.Net.BCrypt.HashPassword("Sportify2026!");
        var user = new Usuario
        {
            Id = 1,
            Nombre = "Ana",
            Apellido = "Admin",
            Correo = "admin@sportify.com",
            ContrasenaHash = passwordHash,
            Activo = true,
            UsuarioRoles = new List<UsuarioRol>
            {
                new() { Rol = new Rol { Nombre = "ADMIN" } }
            }
        };

        var mockUsers = new Mock<IUserRepository>();
        mockUsers.Setup(r => r.GetByEmailAsync("admin@sportify.com")).ReturnsAsync(user);

        var mockJwt = new Mock<IJwtTokenService>();
        var expira = DateTime.UtcNow.AddMinutes(60);
        mockJwt.Setup(j => j.GenerateToken(user, "ADMIN", It.IsAny<DateTime>()))
            .Returns(new SessionToken("jwt-token-test", expira));

        var service = new AuthService(mockUsers.Object, mockJwt.Object);
        var result = await service.LoginAsync(new LoginDto
        {
            Correo = "admin@sportify.com",
            Contrasena = "Sportify2026!"
        });

        Assert.Equal("jwt-token-test", result.Token);
        Assert.Equal(expira, result.TokenExpira); // Antes anunciaba 8 horas para un token de 60 minutos
        Assert.Equal("ADMIN", result.Usuario.Rol);
        Assert.Equal("admin@sportify.com", result.Usuario.Correo);
    }

    [Fact]
    public async Task LoginAsync_InactiveUser_ThrowsUnauthorizedAccessException()
    {
        var user = new Usuario
        {
            Id = 2,
            Correo = "inactivo@sportify.com",
            ContrasenaHash = BCrypt.Net.BCrypt.HashPassword("Sportify2026!"),
            Activo = false
        };

        var mockUsers = new Mock<IUserRepository>();
        mockUsers.Setup(r => r.GetByEmailAsync("inactivo@sportify.com")).ReturnsAsync(user);
        var mockJwt = new Mock<IJwtTokenService>();

        var service = new AuthService(mockUsers.Object, mockJwt.Object);

        async Task<string> Entrar(string correo, string clave) =>
            (await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                service.LoginAsync(new LoginDto { Correo = correo, Contrasena = clave }))).Message;

        Assert.Contains("desactivada", await Entrar("inactivo@sportify.com", "Sportify2026!"));

        // Sin la contraseña se responde igual que a un correo sin cuenta
        Assert.Equal(
            await Entrar("nadie@sportify.com", "OtraClave2026!"),
            await Entrar("inactivo@sportify.com", "OtraClave2026!"));
        mockJwt.Verify(j => j.GenerateToken(It.IsAny<Usuario>(), It.IsAny<string>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Fact]
    public async Task LoginAsync_CorreoSinCuenta_TardaLoMismoQueUnaContrasenaMala()
    {
        var user = new Usuario { Id = 4, Correo = "miembro@sportify.com", ContrasenaHash = BCrypt.Net.BCrypt.HashPassword("Sportify2026!"), Activo = true };
        var mockUsers = new Mock<IUserRepository>();
        mockUsers.Setup(r => r.GetByEmailAsync("miembro@sportify.com")).ReturnsAsync(user);
        var service = new AuthService(mockUsers.Object, Mock.Of<IJwtTokenService>());

        async Task<TimeSpan> Medir(string correo)
        {
            var reloj = System.Diagnostics.Stopwatch.StartNew();
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                service.LoginAsync(new LoginDto { Correo = correo, Contrasena = "OtraClave2026!" }));
            return reloj.Elapsed;
        }

        await Medir("nadie@sportify.com"); // La primera incluye preparar el hash
        var conCuenta = await Medir("miembro@sportify.com");
        var sinCuenta = await Medir("nadie@sportify.com");

        // Margen amplio: antes era veinte veces más rápido
        Assert.True(sinCuenta > conCuenta / 4, $"sin cuenta {sinCuenta.TotalMilliseconds} ms, con cuenta {conCuenta.TotalMilliseconds} ms");
    }

    [Fact]
    public async Task LoginAsync_FiveFailedAttempts_LocksAccountAndBlocksSixthAttemptEvenWithValidPassword()
    {
        var user = new Usuario
        {
            Id = 4,
            Nombre = "Mario",
            Apellido = "Miembro",
            Correo = "miembro@sportify.com",
            ContrasenaHash = BCrypt.Net.BCrypt.HashPassword("CorrectPassword2026!"),
            Activo = true
        };

        var mockUsers = new Mock<IUserRepository>();
        mockUsers.Setup(r => r.GetByEmailAsync("miembro@sportify.com")).ReturnsAsync(user);
        var mockJwt = new Mock<IJwtTokenService>();

        var service = new AuthService(mockUsers.Object, mockJwt.Object);

        for (var i = 1; i <= 5; i++)
        {
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
                service.LoginAsync(new LoginDto
                {
                    Correo = "miembro@sportify.com",
                    Contrasena = "WrongPassword!"
                }));
            Assert.Equal(i, user.IntentosFallidos);
        }

        Assert.NotNull(user.BloqueadoHasta);
        Assert.True(user.BloqueadoHasta > DateTime.UtcNow);

        // El 6to intento es rechazado incluso con la contraseña correcta mientras dure el bloqueo
        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.LoginAsync(new LoginDto
            {
                Correo = "miembro@sportify.com",
                Contrasena = "CorrectPassword2026!"
            }));

        Assert.Contains("bloqueada", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    private static Usuario BuildSessionUser(bool activo = true) => new()
    {
        Id = 4,
        Nombre = "Mario",
        Apellido = "Miembro",
        Correo = "miembro@sportify.com",
        ContrasenaHash = "$2a$11$hash",
        Activo = activo,
        UsuarioRoles = [new UsuarioRol { Rol = new Rol { Nombre = "ENTRENADOR" } }]
    };

    private static (AuthService Service, Mock<IJwtTokenService> Jwt) BuildSessionService(Usuario? user, bool credencialVigente = true)
    {
        var users = new Mock<IUserRepository>();
        users.Setup(r => r.GetByIdAsync(4)).ReturnsAsync(user);
        var jwt = new Mock<IJwtTokenService>();
        jwt.Setup(j => j.MatchesCredential(It.IsAny<Usuario>(), "cred")).Returns(credencialVigente);
        jwt.Setup(j => j.GenerateToken(It.IsAny<Usuario>(), It.IsAny<string>(), It.IsAny<DateTime>()))
            .Returns(new SessionToken("jwt-nuevo", DateTime.UtcNow.AddMinutes(60)));
        jwt.Setup(j => j.GenerateCsrfToken(4)).Returns("csrf-nuevo");
        return (new AuthService(users.Object, jwt.Object), jwt);
    }

    [Fact]
    public async Task RenewAsync_EntregaTokensNuevosConElRolActualYElMismoLimite()
    {
        var (service, jwt) = BuildSessionService(BuildSessionUser());
        var limite = DateTime.UtcNow.AddHours(3);

        var sesion = await service.RenewAsync(new CurrentSession(4, limite, "cred"));

        Assert.Equal("jwt-nuevo", sesion.Token);
        Assert.Equal("csrf-nuevo", sesion.CsrfToken);
        Assert.Equal("ENTRENADOR", sesion.Usuario.Rol);
        jwt.Verify(j => j.GenerateToken(It.IsAny<Usuario>(), "ENTRENADOR", limite), Times.Once);
    }

    [Fact]
    public async Task RenewAsync_NoRenuevaDespuesDelTiempoMaximo()
    {
        var (service, _) = BuildSessionService(BuildSessionUser());

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.RenewAsync(new CurrentSession(4, DateTime.UtcNow.AddSeconds(-1), "cred")));
        Assert.Contains("tiempo máximo", ex.Message);

        // Un token de antes de esta versión no trae el límite
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.RenewAsync(new CurrentSession(4, null, "cred")));
    }

    [Fact]
    public async Task RenewAsync_ConLaContrasenaCambiada_PideIniciarSesion()
    {
        var (service, jwt) = BuildSessionService(BuildSessionUser(), credencialVigente: false);

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.RenewAsync(new CurrentSession(4, DateTime.UtcNow.AddHours(3), "cred")));

        Assert.Contains("contraseña", ex.Message);
        jwt.Verify(j => j.GenerateToken(It.IsAny<Usuario>(), It.IsAny<string>(), It.IsAny<DateTime>()), Times.Never);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RenewAsync_CuentaDesactivadaOBorrada_NoSigue(bool existe)
    {
        var (service, _) = BuildSessionService(existe ? BuildSessionUser(activo: false) : null);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.RenewAsync(new CurrentSession(4, DateTime.UtcNow.AddHours(3), "cred")));
    }

    [Fact]
    public async Task IssueAsync_AbreUnaSesionNuevaDeDoceHoras()
    {
        var (service, jwt) = BuildSessionService(BuildSessionUser());

        await service.IssueAsync(4);

        jwt.Verify(j => j.GenerateToken(
            It.IsAny<Usuario>(),
            "ENTRENADOR",
            It.Is<DateTime>(l => Math.Abs((l - DateTime.UtcNow).TotalHours - AuthService.MaxSessionHours) < 0.01)), Times.Once);
    }

    [Fact]
    public async Task ForgotPasswordAsync_ExistingUser_CreatesTokenExpiringIn15Minutes()
    {
        var user = new Usuario
        {
            Id = 4,
            Correo = "miembro@sportify.com",
            Activo = true
        };

        PasswordResetToken? capturedToken = null;
        var mockUsers = new Mock<IUserRepository>();
        mockUsers.Setup(r => r.GetByEmailAsync("miembro@sportify.com")).ReturnsAsync(user);
        mockUsers.Setup(r => r.GetActiveTokensAsync(4)).ReturnsAsync(new List<PasswordResetToken>());
        mockUsers.Setup(r => r.AddResetTokenAsync(It.IsAny<PasswordResetToken>()))
            .Callback<PasswordResetToken>(t => capturedToken = t)
            .Returns(Task.CompletedTask);

        var service = new AuthService(mockUsers.Object, new Mock<IJwtTokenService>().Object);
        var before = DateTime.UtcNow;

        await service.ForgotPasswordAsync(new ForgotPasswordDto { Correo = "miembro@sportify.com" });

        Assert.NotNull(capturedToken);
        Assert.Equal(4, capturedToken!.UsuarioId);
        Assert.False(capturedToken.Usado);
        Assert.NotEmpty(capturedToken.CodigoHash);

        var ttlMinutes = (capturedToken.Expiracion - before).TotalMinutes;
        Assert.InRange(ttlMinutes, 14.9, 15.5);
        Assert.True(user.SolicitaCambioClave);
    }

    [Fact]
    public async Task ResetPasswordAsync_ValidPin_UpdatesPasswordAndMarksTokenUsed()
    {
        var user = new Usuario
        {
            Id = 4,
            Correo = "miembro@sportify.com",
            ContrasenaHash = BCrypt.Net.BCrypt.HashPassword("OldPass123!"),
            Activo = true,
            IntentosFallidos = 3
        };
        var resetToken = new PasswordResetToken
        {
            Id = 10,
            UsuarioId = 4,
            CodigoHash = BCrypt.Net.BCrypt.HashPassword("123456"),
            Usado = false,
            Expiracion = DateTime.UtcNow.AddMinutes(15)
        };

        var mockUsers = new Mock<IUserRepository>();
        mockUsers.Setup(r => r.GetByEmailAsync("miembro@sportify.com")).ReturnsAsync(user);
        mockUsers.Setup(r => r.GetActiveTokensAsync(4)).ReturnsAsync(new List<PasswordResetToken> { resetToken });

        var service = new AuthService(mockUsers.Object, new Mock<IJwtTokenService>().Object);
        await service.ResetPasswordAsync(new ResetPasswordDto
        {
            Correo = "miembro@sportify.com",
            Pin = "123456",
            NuevaContrasena = "NewPassword2026!",
            ConfirmarContrasena = "NewPassword2026!"
        });

        Assert.True(resetToken.Usado);
        Assert.Equal(0, user.IntentosFallidos);
        Assert.True(BCrypt.Net.BCrypt.Verify("NewPassword2026!", user.ContrasenaHash));
        mockUsers.Verify(r => r.UpdateResetTokenAsync(resetToken), Times.Once);
    }

    [Fact]
    public async Task ResetPasswordAsync_ExpiredToken_ThrowsInvalidOperationException()
    {
        var user = new Usuario
        {
            Id = 4,
            Correo = "miembro@sportify.com",
            ContrasenaHash = BCrypt.Net.BCrypt.HashPassword("OldPass123!"),
            Activo = true
        };
        var expiredToken = new PasswordResetToken
        {
            Id = 11,
            UsuarioId = 4,
            CodigoHash = BCrypt.Net.BCrypt.HashPassword("123456"),
            Usado = false,
            Expiracion = DateTime.UtcNow.AddMinutes(-1) // Caducó hace 1 minuto
        };

        var mockUsers = new Mock<IUserRepository>();
        mockUsers.Setup(r => r.GetByEmailAsync("miembro@sportify.com")).ReturnsAsync(user);
        mockUsers.Setup(r => r.GetActiveTokensAsync(4)).ReturnsAsync(new List<PasswordResetToken> { expiredToken });

        var service = new AuthService(mockUsers.Object, new Mock<IJwtTokenService>().Object);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.ResetPasswordAsync(new ResetPasswordDto
            {
                Correo = "miembro@sportify.com",
                Pin = "123456",
                NuevaContrasena = "NewPassword2026!",
                ConfirmarContrasena = "NewPassword2026!"
            }));
    }
}
