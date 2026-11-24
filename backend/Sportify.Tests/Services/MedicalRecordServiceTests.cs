using Moq;
using Sportify.Application.DTOs.MedicalRecords;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;

namespace Sportify.Tests.Services;

public class MedicalRecordServiceTests
{
    private static SaveMedicalRecordDto CreateValidDto(int guardianCount = 2)
    {
        var guardians = new List<GuardianDto>();
        for (var i = 1; i <= guardianCount; i++)
        {
            guardians.Add(new GuardianDto
            {
                Orden = i,
                Nombres = $"Acudiente {i}",
                Apellidos = "Familia",
                Telefono = $"300111222{i}",
                TipoDocumento = "CC",
                Identificacion = $"8010020{i}",
                TipoSangre = "O+"
            });
        }

        return new SaveMedicalRecordDto
        {
            Apellidos = "Gómez",
            TipoDocumento = "TI",
            Identificacion = "1012345678",
            TipoSangre = "A+",
            Eps = "Sura EPS",
            PolizaSeguro = "Allianz #998877",
            Acudientes = guardians
        };
    }

    [Fact]
    public async Task UpsertAsync_ByMemberWithOneOrTwoGuardians_SavesRecordAndClearsProvisionalDocument()
    {
        var member = new Usuario
        {
            Id = 4,
            Nombre = "Mario",
            Apellido = "Miembro",
            NumeroDocumento = "PROV-000004",
            RequiereActualizarDocumento = true
        };

        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(r => r.GetByIdAsync(4)).ReturnsAsync(member);

        var medicalRepo = new Mock<IMedicalRecordRepository>();
        medicalRepo.Setup(r => r.UpsertAsync(It.IsAny<FichaMedica>()))
            .ReturnsAsync((FichaMedica f) => f);

        var service = new MedicalRecordService(medicalRepo.Object, userRepo.Object);
        var result = await service.UpsertAsync(4, CreateValidDto(guardianCount: 1), requesterUserId: 4, requesterRole: "MIEMBRO");

        Assert.Equal(4, result.UsuarioId);
        Assert.Equal("TI", result.TipoDocumento);
        Assert.Equal("1012345678", result.Identificacion);
        Assert.Single(result.Acudientes);
        Assert.False(member.RequiereActualizarDocumento);
        Assert.Equal("1012345678", member.NumeroDocumento);
    }

    [Fact]
    public async Task UpsertAsync_WithoutGuardians_ThrowsInvalidOperationException()
    {
        var userRepo = new Mock<IUserRepository>();
        var medicalRepo = new Mock<IMedicalRecordRepository>();
        var service = new MedicalRecordService(medicalRepo.Object, userRepo.Object);

        var dto = CreateValidDto(guardianCount: 0);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpsertAsync(4, dto, requesterUserId: 4, requesterRole: "MIEMBRO"));
    }

    [Fact]
    public async Task GetByUserIdAsync_ByContador_ThrowsUnauthorizedAccessException()
    {
        var service = new MedicalRecordService(new Mock<IMedicalRecordRepository>().Object, new Mock<IUserRepository>().Object);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.GetByUserIdAsync(targetUserId: 4, requesterUserId: 2, requesterRole: "CONTADOR"));
    }

    [Fact]
    public async Task GetByUserIdAsync_ByOtherMember_ThrowsUnauthorizedAccessException()
    {
        var service = new MedicalRecordService(new Mock<IMedicalRecordRepository>().Object, new Mock<IUserRepository>().Object);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.GetByUserIdAsync(targetUserId: 4, requesterUserId: 99, requesterRole: "MIEMBRO"));
    }

    [Fact]
    public async Task GetByUserIdAsync_ByCoach_AllowsReadOnlyAccess_WhileUpsertByCoachIsForbidden()
    {
        var ficha = new FichaMedica
        {
            Id = 1,
            UsuarioId = 4,
            Apellidos = "Gómez",
            TipoDocumento = "TI",
            Identificacion = "1012345678",
            TipoSangre = "A+",
            Eps = "Sanitas",
            Acudientes = new List<Acudiente>
            {
                new() { Orden = 1, Nombres = "Ana", Apellidos = "Gómez", Telefono = "3100001111", TipoDocumento = "CC", Identificacion = "52000111", TipoSangre = "O+" }
            }
        };

        var medicalRepo = new Mock<IMedicalRecordRepository>();
        medicalRepo.Setup(r => r.GetByUsuarioIdAsync(4)).ReturnsAsync(ficha);
        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(r => r.GetByIdAsync(4)).ReturnsAsync(BuildUserWithRole(4, "MIEMBRO"));

        var service = new MedicalRecordService(medicalRepo.Object, userRepo.Object);

        var viewedByCoach = await service.GetByUserIdAsync(targetUserId: 4, requesterUserId: 3, requesterRole: "ENTRENADOR");
        Assert.NotNull(viewedByCoach);
        Assert.Equal("Sanitas", viewedByCoach!.Eps);

        // El entrenador la ve pero NO la puede editar
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.UpsertAsync(targetUserId: 4, CreateValidDto(), requesterUserId: 3, requesterRole: "ENTRENADOR"));
    }

    [Theory]
    [InlineData("ADMIN")]
    [InlineData("CONTADOR")]
    [InlineData("ENTRENADOR")]
    public async Task GetByUserIdAsync_ByCoach_RechazaLaFichaDeUnUsuarioDelPersonal(string targetRole)
    {
        var medicalRepo = new Mock<IMedicalRecordRepository>();
        medicalRepo.Setup(r => r.GetByUsuarioIdAsync(1)).ReturnsAsync(new FichaMedica { Id = 9, UsuarioId = 1, Eps = "Sura" });
        var userRepo = new Mock<IUserRepository>();
        userRepo.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(BuildUserWithRole(1, targetRole));

        var service = new MedicalRecordService(medicalRepo.Object, userRepo.Object);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.GetByUserIdAsync(targetUserId: 1, requesterUserId: 3, requesterRole: "ENTRENADOR"));
        medicalRepo.Verify(r => r.GetByUsuarioIdAsync(It.IsAny<int>()), Times.Never);

        // El ADMIN sí la consulta
        var byAdmin = await service.GetByUserIdAsync(targetUserId: 1, requesterUserId: 99, requesterRole: "ADMIN");
        Assert.Equal("Sura", byAdmin!.Eps);
    }

    private static Usuario BuildUserWithRole(int id, string role) => new()
    {
        Id = id,
        Nombre = "Usuario",
        Apellido = role,
        UsuarioRoles = new List<UsuarioRol> { new() { Rol = new Rol { Nombre = role } } }
    };
}
