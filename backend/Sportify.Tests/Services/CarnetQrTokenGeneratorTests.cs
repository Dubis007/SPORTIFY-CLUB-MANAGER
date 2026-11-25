using Moq;
using Sportify.Application.Interfaces;
using Sportify.Application.Security;
using Sportify.Application.Services;
using Sportify.Domain.Entities;

namespace Sportify.Tests.Services;

public class CarnetQrTokenGeneratorTests
{
    // UUID de versión 1 que dejaba UPDATE Usuarios SET CarnetQrToken = LOWER(REPLACE(UUID(), '-', ''))
    private const string MariaDbUuidV1Token = "2038f706e7b911f1a42224b2b9db5b92";

    [Fact]
    public void NewToken_Devuelve64CaracteresHexadecimalesEnMinusculaYNoSeRepite()
    {
        var tokens = Enumerable.Range(0, 200).Select(_ => CarnetQrTokenGenerator.NewToken()).ToList();

        Assert.All(tokens, t =>
        {
            Assert.Equal(CarnetQrTokenGenerator.TokenLength, t.Length);
            Assert.Matches("^[0-9a-f]{64}$", t);
        });
        Assert.Equal(tokens.Count, tokens.Distinct().Count());
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("   ", true)]
    [InlineData(MariaDbUuidV1Token, true)]
    [InlineData("9f0c2a4be1d34c6f8a1b2c3d4e5f6a7b", false)] // GUID aleatorio (versión 4) generado antes con Guid.NewGuid()
    [InlineData("qr-token-activo-123", false)]
    public void NeedsRegeneration_DetectaTokensVaciosYUuidVersion1(string? token, bool expected)
    {
        Assert.Equal(expected, CarnetQrTokenGenerator.NeedsRegeneration(token));
    }

    [Fact]
    public void NeedsRegeneration_ConservaLosTokensNuevos()
    {
        Assert.False(CarnetQrTokenGenerator.NeedsRegeneration(CarnetQrTokenGenerator.NewToken()));
    }

    [Fact]
    public async Task GetCarnetByUserIdAsync_ReemplazaElTokenUuidVersion1PorUnoAleatorio()
    {
        var user = new Usuario
        {
            Id = 4,
            Nombre = "Mario",
            Apellido = "Miembro",
            Activo = true,
            CarnetQrToken = MariaDbUuidV1Token,
            UsuarioRoles = new List<UsuarioRol> { new() { Rol = new Rol { Nombre = "MIEMBRO" } } }
        };
        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(r => r.GetByIdAsync(4)).ReturnsAsync(user);

        var service = new VirtualCarnetService(
            userRepo.Object, new Mock<IFileStorageService>().Object, new Mock<IPaymentRepository>().Object);
        var carnet = await service.GetCarnetByUserIdAsync(4, requesterUserId: 4, requesterRole: "MIEMBRO");

        Assert.NotNull(carnet);
        Assert.NotEqual(MariaDbUuidV1Token, carnet!.QrToken);
        Assert.Equal(CarnetQrTokenGenerator.TokenLength, carnet.QrToken.Length);
        userRepo.Verify(r => r.UpdateAsync(It.Is<Usuario>(u => u.CarnetQrToken == carnet.QrToken)), Times.Once);
    }
}
