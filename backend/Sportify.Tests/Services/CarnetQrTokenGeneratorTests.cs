using Moq;
using Sportify.Application.Interfaces;
using Sportify.Application.Security;
using Sportify.Application.Services;
using Sportify.Domain.Entities;

namespace Sportify.Tests.Services;

public class CarnetQrTokenGeneratorTests
{
    private readonly Mock<IUserRepository> _users = new();

    private VirtualCarnetService Service() => new(
        _users.Object, new Mock<IFileStorageService>().Object, new Mock<IPaymentRepository>().Object);

    /// <summary>Titular con un código vigente: la huella es la de sus datos.</summary>
    private Usuario Titular(Action<Usuario>? cambios = null)
    {
        var user = new Usuario
        {
            Id = 4,
            Nombre = "Mario",
            Apellido = "Miembro",
            Activo = true,
            Categoria = "JUVENIL",
            FotoCarnetRuta = "carnet-photos/foto.png",
            SedeId = 2,
            Sede = new Sede { Id = 2, Nombre = "Club Norte" },
            UsuarioRoles = [new UsuarioRol { Rol = new Rol { Nombre = "MIEMBRO" } }],
            CarnetQrToken = "token-vigente"
        };
        user.CarnetQrHuella = VirtualCarnetService.FingerprintOf(user);
        cambios?.Invoke(user);

        _users.Setup(r => r.GetByIdAsync(4)).ReturnsAsync(user);
        _users.Setup(r => r.GetByCarnetQrTokenAsync("token-vigente")).ReturnsAsync(user);
        _users.Setup(r => r.ReplaceCarnetQrAsync(4, It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync((int _, string _, string nuevo) => nuevo);
        return user;
    }

    public static TheoryData<string, Action<Usuario>> CambiosDelCarnet => new()
    {
        { "nombre", u => u.Nombre = "Mario Andrés" },
        { "apellido", u => u.Apellido = "Pérez" },
        { "categoría", u => u.Categoria = "MAYORES" },
        { "sin categoría", u => u.Categoria = null },
        { "foto", u => u.FotoCarnetRuta = "carnet-photos/otra.png" },
        { "modalidad", u => u.Sede = new Sede { Id = 1, Nombre = "Escuela Sur" } },
        { "rol", u => u.UsuarioRoles = [new UsuarioRol { Rol = new Rol { Nombre = "ENTRENADOR" } }] }
    };

    public static TheoryData<string, Action<Usuario>> CambiosQueNoSonDelCarnet => new()
    {
        { "correo", u => u.Correo = "otro@sportify.com" },
        { "contraseña", u => u.ContrasenaHash = "otra" },
        { "documento", u => u.NumeroDocumento = "123" },
        { "estado de la cuenta", u => u.Activo = false },
        { "autorización en mora", u => u.AutorizadoEntrenarEnMora = true },
        { "tema", u => u.PreferenciaTema = "dark" }
    };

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

    [Fact]
    public void Fingerprint_NoConfundeDatosQueSeCorrenDeCampo()
    {
        Assert.NotEqual(
            CarnetQrTokenGenerator.Fingerprint("Ana", "MIEMBRO", "CLUB", "A,B", null),
            CarnetQrTokenGenerator.Fingerprint("Ana", "MIEMBRO", "CLUB", "A", "B"));
        Assert.Matches("^[0-9a-f]{64}$", CarnetQrTokenGenerator.Fingerprint("Ana", "MIEMBRO", "CLUB", null, null));
    }

    [Fact]
    public async Task ConLosMismosDatos_ElCodigoSeConservaYSirve()
    {
        Titular();

        var carnet = await Service().GetCarnetByUserIdAsync(4, requesterUserId: 4, requesterRole: "MIEMBRO");

        Assert.Equal("token-vigente", carnet!.QrToken);
        Assert.Equal("Mario Miembro", (await Service().VerifyByQrTokenAsync("token-vigente"))!.NombreCompleto);
        _users.Verify(r => r.ReplaceCarnetQrAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Theory]
    [MemberData(nameof(CambiosDelCarnet))]
    public async Task SiCambianLosDatosDelCarnet_ElCodigoAnteriorNoSirveYSeGeneraOtro(string dato, Action<Usuario> cambio)
    {
        var user = Titular(cambio);

        // Aunque el titular no haya vuelto a abrir su carnet
        Assert.Null(await Service().VerifyByQrTokenAsync("token-vigente"));
        Assert.Null(await Service().GetPhotoByQrTokenAsync("token-vigente"));

        var carnet = await Service().GetCarnetByUserIdAsync(4, requesterUserId: 4, requesterRole: "MIEMBRO");
        Assert.True(carnet!.QrToken.Length == CarnetQrTokenGenerator.TokenLength, dato);
        Assert.Contains(carnet.QrToken, carnet.QrVerificationPath);
        Assert.Contains(carnet.QrToken, carnet.FotoUrl);
        _users.Verify(r => r.ReplaceCarnetQrAsync(4, VirtualCarnetService.FingerprintOf(user), carnet.QrToken), Times.Once);
    }

    [Theory]
    [MemberData(nameof(CambiosQueNoSonDelCarnet))]
    public async Task LoQueNoMuestraElCarnet_NoCambiaElCodigo(string dato, Action<Usuario> cambio)
    {
        Titular(cambio);

        var carnet = await Service().GetCarnetByUserIdAsync(4, requesterUserId: 4, requesterRole: "MIEMBRO");

        Assert.True(carnet!.QrToken == "token-vigente", dato);
        Assert.NotNull(await Service().VerifyByQrTokenAsync("token-vigente"));
    }

    [Fact]
    public async Task PersonalConCategoriaGuardadaDeAntes_ElCarnetNoLaMuestraNiDependeDeElla()
    {
        var sofia = Titular(u => u.UsuarioRoles = [new UsuarioRol { Rol = new Rol { Nombre = "ENTRENADOR" } }]);
        sofia.CarnetQrHuella = VirtualCarnetService.FingerprintOf(sofia);
        sofia.Categoria = null;

        var verificacion = await Service().VerifyByQrTokenAsync("token-vigente");
        Assert.NotNull(verificacion);

        sofia.Categoria = "MENORES";
        var carnet = await Service().GetCarnetByUserIdAsync(4, requesterUserId: 4, requesterRole: "ENTRENADOR");

        Assert.Equal("token-vigente", carnet!.QrToken);
        Assert.Null(carnet.Categoria);
        Assert.Null((await Service().VerifyByQrTokenAsync("token-vigente"))!.Categoria);
    }

    [Fact]
    public async Task UnCodigoAnteriorSinHuella_NoSirveYSeReemplaza()
    {
        Titular(u => u.CarnetQrHuella = null);

        Assert.Null(await Service().VerifyByQrTokenAsync("token-vigente"));
        var carnet = await Service().GetCarnetByUserIdAsync(4, requesterUserId: 4, requesterRole: "MIEMBRO");
        Assert.Equal(CarnetQrTokenGenerator.TokenLength, carnet!.QrToken.Length);
    }

    [Fact]
    public async Task SiOtraPeticionYaLoGenero_MuestraEseMismoCodigo()
    {
        Titular(u => u.CarnetQrToken = null);
        _users.Setup(r => r.ReplaceCarnetQrAsync(4, It.IsAny<string>(), It.IsAny<string>())).ReturnsAsync("el-de-la-otra");

        var carnet = await Service().GetCarnetByUserIdAsync(4, requesterUserId: 4, requesterRole: "MIEMBRO");

        Assert.Equal("el-de-la-otra", carnet!.QrToken);
    }

    [Fact]
    public async Task UnCodigoInexistente_NoSirve()
    {
        Titular();
        Assert.Null(await Service().VerifyByQrTokenAsync("no-existe"));
        Assert.Null(await Service().GetPhotoByQrTokenAsync("no-existe"));
    }
}
