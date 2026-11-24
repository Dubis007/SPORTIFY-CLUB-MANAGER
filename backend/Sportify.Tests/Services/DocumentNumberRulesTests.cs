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
        var service = new MemberProfileService(repo.Object);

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
