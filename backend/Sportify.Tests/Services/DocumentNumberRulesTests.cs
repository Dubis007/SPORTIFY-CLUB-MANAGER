using Moq;
using Sportify.Application.DTOs.MedicalRecords;
using Sportify.Application.DTOs.Users;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;
using Sportify.Domain.Rules;

namespace Sportify.Tests.Services;

public class DocumentNumberRulesTests
{
    [Theory]
    [InlineData("52000111", "52000111")]
    [InlineData(" 1012345678 ", "1012345678")]
    [InlineData("1.012.345.678", "1012345678")]
    [InlineData("97031512345", "97031512345")]
    public void ValidateDocumentNumber_DocumentoReal_SeNormaliza(string entrada, string esperado)
    {
        Assert.Equal(esperado, SportifyCategoryRules.ValidateDocumentNumber(entrada));
    }

    [Theory]
    [InlineData("")]
    [InlineData("1234")]
    [InlineData("123456789012")]
    [InlineData("10123A5678")]
    [InlineData("PROV-000004")]
    [InlineData("１２３４５６７")] // dígitos de ancho completo: no son ASCII
    public void ValidateDocumentNumber_ValorNoValido_LanzaArgumentException(string entrada)
    {
        Assert.Throws<ArgumentException>(() => SportifyCategoryRules.ValidateDocumentNumber(entrada));
    }

    [Fact]
    public void ValidateDocumentNumber_Los80CaracteresDeLaPrueba_SeRechazan()
    {
        var valor = new string('9', 40) + new string('A', 40);

        var ex = Assert.Throws<ArgumentException>(() => SportifyCategoryRules.ValidateDocumentNumber(valor));
        Assert.Contains("solo dígitos", ex.Message);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("prov-00a1b2", true)]
    [InlineData("1012345678", false)]
    public void NormalizeDocumentForWrite_VacioProvisionalOReal(string? entrada, bool esProvisional)
    {
        var (numero, provisional) = SportifyCategoryRules.NormalizeDocumentForWrite(entrada);

        Assert.Equal(esProvisional, provisional);
        if (esProvisional)
            Assert.StartsWith("PROV-", numero);
    }

    [Theory]
    [InlineData("PROV-")]
    [InlineData("PROV-<script>")]
    [InlineData("PROV-1234567890123")]
    public void NormalizeDocumentForWrite_ProvisionalMalFormado_SeRechaza(string entrada)
    {
        Assert.Throws<ArgumentException>(() => SportifyCategoryRules.NormalizeDocumentForWrite(entrada));
    }

    [Fact]
    public async Task UpdateDocumentAsync_DocumentoConLetras_SeRechazaSinGuardar()
    {
        var repo = new Mock<IMemberProfileRepository>();
        repo.Setup(r => r.GetUserByIdAsync(4)).ReturnsAsync(new Usuario { Id = 4, NumeroDocumento = "PROV-000004" });
        var service = new MemberProfileService(repo.Object, Mock.Of<IUserRepository>());

        await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateDocumentAsync(4, "CC", "ABC" + new string('1', 77)));
        repo.Verify(r => r.UpdateUserAsync(It.IsAny<Usuario>()), Times.Never);

        Assert.True(await service.UpdateDocumentAsync(4, "cc", "1.012.345.678"));
        repo.Verify(r => r.UpdateUserAsync(It.Is<Usuario>(u => u.NumeroDocumento == "1012345678" && u.TipoDocumento == "CC")), Times.Once);
    }

    [Fact]
    public async Task UpdateAsync_ConservarElDocumentoActual_NoLoVuelveAValidar()
    {
        // Un valor guardado antes de la regla no debe impedir editar el resto de datos
        var usuario = new Usuario { Id = 4, Nombre = "Mario", Apellido = "Miembro", Correo = "miembro@sportify.com", NumeroDocumento = "DOC-ANTIGUO" };
        var repo = new Mock<IUserRepository>();
        repo.Setup(r => r.GetByIdAsync(4)).ReturnsAsync(usuario);
        var service = new UserService(repo.Object);

        await service.UpdateAsync(4, new UpdateUserDto
        {
            Nombre = "Mario A.",
            Apellido = "Miembro",
            Correo = "miembro@sportify.com",
            NumeroDocumento = "DOC-ANTIGUO"
        });
        Assert.Equal("Mario A.", usuario.Nombre);

        await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateAsync(4, new UpdateUserDto
        {
            Nombre = "Mario A.",
            Apellido = "Miembro",
            Correo = "miembro@sportify.com",
            NumeroDocumento = "OTRO-NO-VALIDO"
        }));
    }

    /// <summary>El documento 1012345678 es de la cuenta 9.</summary>
    private static Mock<IUserRepository> RepoConDocumentoOcupado(Usuario usuario)
    {
        var repo = new Mock<IUserRepository>();
        repo.Setup(r => r.GetByIdAsync(usuario.Id)).ReturnsAsync(usuario);
        repo.Setup(r => r.DocumentExistsAsync("1012345678", It.IsAny<int?>()))
            .ReturnsAsync((string _, int? excluido) => excluido != 9);
        return repo;
    }

    private static Usuario Mario() =>
        new() { Id = 4, Nombre = "Mario", Apellido = "Miembro", Correo = "miembro@sportify.com", NumeroDocumento = "PROV-000004" };

    private static SaveMedicalRecordDto Ficha(string identificacion) => new()
    {
        Apellidos = "Miembro",
        TipoDocumento = "TI",
        Identificacion = identificacion,
        TipoSangre = "A+",
        Eps = "Sanitas",
        Acudientes = [new() { Nombres = "Ana", Apellidos = "Gómez", Telefono = "3100001111", TipoDocumento = "CC", Identificacion = "52000111", TipoSangre = "O+" }]
    };

    [Fact]
    public async Task DocumentoDeOtraCuenta_NoSeAceptaAlCrearNiAlEditar()
    {
        var repo = RepoConDocumentoOcupado(Mario());
        var service = new UserService(repo.Object);

        var alCrear = await Assert.ThrowsAsync<InvalidOperationException>(() => service.CreateAsync(new CreateUserDto
        {
            Nombre = "Nueva",
            Apellido = "Cuenta",
            Correo = "nueva@sportify.com",
            Contrasena = "Password2026!",
            RolNombre = "MIEMBRO",
            NumeroDocumento = "1.012.345.678"
        }));
        Assert.Contains("1012345678 ya está registrado", alCrear.Message);
        repo.Verify(r => r.CreateAsync(It.IsAny<Usuario>(), It.IsAny<string>()), Times.Never);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateAsync(4, new UpdateUserDto
        {
            Nombre = "Mario",
            Apellido = "Miembro",
            Correo = "miembro@sportify.com",
            NumeroDocumento = "1012345678"
        }));
        repo.Verify(r => r.UpdateAsync(It.IsAny<Usuario>()), Times.Never);
    }

    [Fact]
    public async Task DocumentoDeOtraCuenta_NoSeAceptaEnElPerfilNiEnLaFichaMedica()
    {
        var mario = Mario();
        var usuarios = RepoConDocumentoOcupado(mario);
        var perfiles = new Mock<IMemberProfileRepository>();
        perfiles.Setup(r => r.GetUserByIdAsync(4)).ReturnsAsync(mario);
        var fichas = new Mock<IMedicalRecordRepository>();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new MemberProfileService(perfiles.Object, usuarios.Object).UpdateDocumentAsync(4, "CC", "1012345678"));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new MedicalRecordService(fichas.Object, usuarios.Object).UpsertAsync(4, Ficha("1012345678"), 4, "MIEMBRO"));

        Assert.Equal("PROV-000004", mario.NumeroDocumento);
        perfiles.Verify(r => r.UpdateUserAsync(It.IsAny<Usuario>()), Times.Never);
        fichas.Verify(r => r.UpsertAsync(It.IsAny<FichaMedica>()), Times.Never);
    }

    [Fact]
    public async Task DocumentoPropio_SeConservaAunqueEsteRepetidoDesdeAntes()
    {
        // Dos cuentas que ya lo compartían: guardar la ficha u otro dato de una no se bloquea
        var mario = Mario();
        mario.NumeroDocumento = "1012345678";
        var usuarios = RepoConDocumentoOcupado(mario);
        var perfiles = new Mock<IMemberProfileRepository>();
        perfiles.Setup(r => r.GetUserByIdAsync(4)).ReturnsAsync(mario);
        var fichas = new Mock<IMedicalRecordRepository>();
        fichas.Setup(r => r.UpsertAsync(It.IsAny<FichaMedica>())).ReturnsAsync((FichaMedica f) => f);

        Assert.True(await new MemberProfileService(perfiles.Object, usuarios.Object).UpdateDocumentAsync(4, "CC", "1012345678"));
        var ficha = await new MedicalRecordService(fichas.Object, usuarios.Object).UpsertAsync(4, Ficha("1012345678"), 4, "MIEMBRO");

        Assert.Equal("1012345678", ficha.Identificacion);
    }

    [Fact]
    public async Task UpsertAsync_IdentificacionDelAcudienteConLetras_SeRechaza()
    {
        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(r => r.GetByIdAsync(4)).ReturnsAsync(new Usuario { Id = 4, Nombre = "Mario" });
        var medicalRepo = new Mock<IMedicalRecordRepository>();
        var service = new MedicalRecordService(medicalRepo.Object, userRepo.Object);

        var dto = new SaveMedicalRecordDto
        {
            Apellidos = "Gómez",
            TipoDocumento = "TI",
            Identificacion = "1012345678",
            TipoSangre = "A+",
            Eps = "Sanitas",
            Acudientes =
            [
                new() { Nombres = "Ana", Apellidos = "Gómez", Telefono = "3100001111", TipoDocumento = "CC", Identificacion = "52-000-111-X", TipoSangre = "O+" }
            ]
        };

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.UpsertAsync(targetUserId: 4, dto, requesterUserId: 4, requesterRole: "MIEMBRO"));
        medicalRepo.Verify(r => r.UpsertAsync(It.IsAny<FichaMedica>()), Times.Never);
        userRepo.Verify(r => r.UpdateAsync(It.IsAny<Usuario>()), Times.Never);
    }
}
