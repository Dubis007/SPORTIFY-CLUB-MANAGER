using System.ComponentModel.DataAnnotations;
using Moq;
using Sportify.Application.DTOs.Registrations;
using Sportify.Application.DTOs.Trainings;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Domain.Time;

namespace Sportify.Tests.Services;

public class RegistrationServiceTests
{
    [Fact]
    public async Task CreateAsync_NuevaConvocatoria_NaceSiemprePendienteAunqueElClienteEnvieOtroEstado()
    {
        var mockRepo = RepoConCompetenciaYDeportista();
        mockRepo.Setup(r => r.ExistsAsync(4, 9)).ReturnsAsync(false);

        var service = new RegistrationService(mockRepo.Object);
        var result = await service.CreateAsync(new SaveRegistrationDto
        {
            UsuarioId = 4,
            CompetenciaId = 9,
            Estado = EstadoInscripcion.CONFIRMADA
        });

        Assert.NotNull(result);
        Assert.Equal(4, result!.UsuarioId);
        Assert.Equal(9, result.CompetenciaId);
        Assert.Equal(EstadoInscripcion.PENDIENTE, result.Estado);
        Assert.Equal(ColombiaClock.Now, result.FechaInscripcion, TimeSpan.FromMinutes(1));
        mockRepo.Verify(
            r => r.AddAsync(It.Is<InscripcionCompetencia>(i => i.Estado == EstadoInscripcion.PENDIENTE)),
            Times.Once);
    }

    [Fact]
    public async Task CreateAsync_DuplicateUserAndCompetition_ReturnsNull()
    {
        var mockRepo = RepoConCompetenciaYDeportista();
        mockRepo.Setup(r => r.ExistsAsync(4, 9)).ReturnsAsync(true);

        var service = new RegistrationService(mockRepo.Object);
        var result = await service.CreateAsync(new SaveRegistrationDto
        {
            UsuarioId = 4,
            CompetenciaId = 9,
            Estado = EstadoInscripcion.PENDIENTE
        });

        Assert.Null(result);
        mockRepo.Verify(r => r.AddAsync(It.IsAny<InscripcionCompetencia>()), Times.Never);
    }

    private static Mock<IRegistrationRepository> RepoConCompetenciaYDeportista()
    {
        var mockRepo = new Mock<IRegistrationRepository>();
        mockRepo.Setup(r => r.CompetitionExistsAsync(9)).ReturnsAsync(true);
        mockRepo.Setup(r => r.IsActiveMemberAsync(4)).ReturnsAsync(true);
        return mockRepo;
    }

    [Fact]
    public async Task CreateAsync_CompetenciaInexistenteOEliminada_RespondeNoEncontrada()
    {
        var mockRepo = RepoConCompetenciaYDeportista();

        await Assert.ThrowsAsync<KeyNotFoundException>(() => new RegistrationService(mockRepo.Object)
            .CreateAsync(new SaveRegistrationDto { UsuarioId = 4, CompetenciaId = 99 }));

        mockRepo.Verify(r => r.AddAsync(It.IsAny<InscripcionCompetencia>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_QuienNoEsDeportistaActivo_NoSeConvoca()
    {
        var mockRepo = RepoConCompetenciaYDeportista();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => new RegistrationService(mockRepo.Object)
            .CreateAsync(new SaveRegistrationDto { UsuarioId = 3, CompetenciaId = 9 }));

        Assert.Contains("deportistas activos", ex.Message);
        mockRepo.Verify(r => r.AddAsync(It.IsAny<InscripcionCompetencia>()), Times.Never);
    }

    [Fact]
    public void ElEstadoDeInscripcionYElDeAsistencia_SonDeLaLista()
    {
        static bool Valido(object dto) => Validator.TryValidateObject(dto, new ValidationContext(dto), null, true);

        Assert.True(Valido(new SaveRegistrationDto { UsuarioId = 4, CompetenciaId = 9, Estado = EstadoInscripcion.PAGO }));
        Assert.False(Valido(new SaveRegistrationDto { UsuarioId = 4, CompetenciaId = 9, Estado = (EstadoInscripcion)99 }));
        Assert.True(Valido(new MarkAttendanceDto { UsuarioId = 4, Estado = EstadoAsistencia.EXCUSA }));
        Assert.False(Valido(new MarkAttendanceDto { UsuarioId = 4, Estado = (EstadoAsistencia)99 }));
    }

    private static InscripcionCompetencia BuildInvitation(int usuarioId, EstadoInscripcion estado) => new()
    {
        Id = 7,
        CompetenciaId = 9,
        UsuarioId = usuarioId,
        Estado = estado
    };

    [Fact]
    public async Task RespondToInvitationAsync_AceptaConMembresiaActiva_QuedaConfirmada()
    {
        var invitation = BuildInvitation(usuarioId: 4, EstadoInscripcion.PENDIENTE);
        var mockRepo = new Mock<IRegistrationRepository>();
        mockRepo.Setup(r => r.GetByIdAsync(7)).ReturnsAsync(invitation);
        mockRepo.Setup(r => r.HasActiveMembershipAsync(4)).ReturnsAsync(true);

        var service = new RegistrationService(mockRepo.Object);
        var result = await service.RespondToInvitationAsync(registrationId: 7, userId: 4, accept: true);

        Assert.Equal(EstadoInscripcion.CONFIRMADA, result.Estado);
        mockRepo.Verify(r => r.UpdateAsync(invitation), Times.Once);
    }

    [Fact]
    public async Task RespondToInvitationAsync_AceptaSinMembresiaActiva_LanzaInvalidOperationYSiguePendiente()
    {
        var invitation = BuildInvitation(usuarioId: 4, EstadoInscripcion.PENDIENTE);
        var mockRepo = new Mock<IRegistrationRepository>();
        mockRepo.Setup(r => r.GetByIdAsync(7)).ReturnsAsync(invitation);
        mockRepo.Setup(r => r.HasActiveMembershipAsync(4)).ReturnsAsync(false);

        var service = new RegistrationService(mockRepo.Object);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.RespondToInvitationAsync(registrationId: 7, userId: 4, accept: true));

        Assert.Contains("RN-03", ex.Message);
        Assert.Equal(EstadoInscripcion.PENDIENTE, invitation.Estado);
        mockRepo.Verify(r => r.UpdateAsync(It.IsAny<InscripcionCompetencia>()), Times.Never);
    }

    [Fact]
    public async Task RespondToInvitationAsync_Rechaza_QuedaCanceladaSinExigirMembresia()
    {
        var invitation = BuildInvitation(usuarioId: 4, EstadoInscripcion.PENDIENTE);
        var mockRepo = new Mock<IRegistrationRepository>();
        mockRepo.Setup(r => r.GetByIdAsync(7)).ReturnsAsync(invitation);

        var service = new RegistrationService(mockRepo.Object);
        var result = await service.RespondToInvitationAsync(registrationId: 7, userId: 4, accept: false);

        Assert.Equal(EstadoInscripcion.CANCELADA, result.Estado);
        mockRepo.Verify(r => r.HasActiveMembershipAsync(It.IsAny<int>()), Times.Never);
        mockRepo.Verify(r => r.UpdateAsync(invitation), Times.Once);
    }

    [Fact]
    public async Task RespondToInvitationAsync_ConvocatoriaDeOtroDeportista_RespondeNoEncontrada()
    {
        var invitation = BuildInvitation(usuarioId: 99, EstadoInscripcion.PENDIENTE);
        var mockRepo = new Mock<IRegistrationRepository>();
        mockRepo.Setup(r => r.GetByIdAsync(7)).ReturnsAsync(invitation);

        var service = new RegistrationService(mockRepo.Object);

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            service.RespondToInvitationAsync(registrationId: 7, userId: 4, accept: true));

        Assert.Equal(EstadoInscripcion.PENDIENTE, invitation.Estado);
        mockRepo.Verify(r => r.UpdateAsync(It.IsAny<InscripcionCompetencia>()), Times.Never);
    }

    [Theory]
    [InlineData(EstadoInscripcion.CONFIRMADA)]
    [InlineData(EstadoInscripcion.CANCELADA)]
    [InlineData(EstadoInscripcion.PAGO)]
    public async Task RespondToInvitationAsync_ConvocatoriaYaRespondida_LanzaInvalidOperation(EstadoInscripcion estado)
    {
        var invitation = BuildInvitation(usuarioId: 4, estado);
        var mockRepo = new Mock<IRegistrationRepository>();
        mockRepo.Setup(r => r.GetByIdAsync(7)).ReturnsAsync(invitation);

        var service = new RegistrationService(mockRepo.Object);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.RespondToInvitationAsync(registrationId: 7, userId: 4, accept: true));

        mockRepo.Verify(r => r.UpdateAsync(It.IsAny<InscripcionCompetencia>()), Times.Never);
    }
}
