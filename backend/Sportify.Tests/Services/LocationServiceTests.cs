using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Sportify.Api.Controllers;
using Sportify.Api.Middlewares;
using Sportify.Application.DTOs.Locations;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;
using Sportify.Domain.Rules;
using Sportify.Infrastructure.Security;

namespace Sportify.Tests.Services;

public class LocationServiceTests
{
    [Fact]
    public async Task CreateAsync_ValidLocation_PersistsAndReturnsLocationDto()
    {
        var mockRepo = new Mock<ILocationRepository>();
        mockRepo.Setup(r => r.AddAsync(It.IsAny<Sede>()))
            .ReturnsAsync((Sede s) =>
            {
                s.Id = 3;
                return s;
            });

        var service = new LocationService(mockRepo.Object);
        var created = await service.CreateAsync(new SaveLocationDto
        {
            Nombre = "Complejo Deportivo Occidente",
            Ciudad = "Bogotá",
            Direccion = "Av. Boyacá #72-10",
            Telefono = "3001234567",
            Activo = true
        });

        Assert.Equal(3, created.Id);
        Assert.Equal("Complejo Deportivo Occidente", created.Nombre);
        Assert.True(created.Activo);
    }

    private static SaveLocationDto SedeValida() => new()
    {
        Nombre = "Complejo Deportivo Occidente",
        Ciudad = "Bogotá",
        Direccion = "Av. Boyacá #72-10",
        Telefono = "3001234567"
    };

    [Fact]
    public void DatosDeLaSede_TienenLimites()
    {
        static bool Valido(SaveLocationDto dto) => Validator.TryValidateObject(dto, new ValidationContext(dto), null, true);
        static SaveLocationDto Con(Action<SaveLocationDto> cambio)
        {
            var dto = SedeValida();
            cambio(dto);
            return dto;
        }

        Assert.True(Valido(SedeValida()));
        Assert.True(Valido(Con(d => d.Telefono = null)));
        Assert.False(Valido(Con(d => d.Nombre = "")));
        Assert.False(Valido(Con(d => d.Nombre = new string('n', 151))));
        Assert.False(Valido(Con(d => d.Direccion = "")));
        Assert.False(Valido(Con(d => d.Direccion = new string('d', 151))));
        Assert.False(Valido(Con(d => d.Ciudad = "")));
        Assert.False(Valido(Con(d => d.Ciudad = new string('c', 101))));
        Assert.False(Valido(Con(d => d.Telefono = new string('3', 31))));

        // La dirección más larga cabe cifrada en la columna (500)
        Assert.True(AesSensitiveDataProtector.EncryptStatic(new string('ñ', 150)).Length <= 500);
    }

    [Fact]
    public async Task LosTextosDeLaSede_SeLimpianYSeRechazanLosScripts()
    {
        var sede = new Sede { Id = 2 };
        var mockRepo = new Mock<ILocationRepository>();
        mockRepo.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(sede);
        var service = new LocationService(mockRepo.Object);

        var dto = SedeValida();
        dto.Nombre = "  Sede <b>Norte</b> ";
        dto.Telefono = "   ";
        await service.UpdateAsync(2, dto);
        Assert.Equal("Sede Norte", sede.Nombre);
        Assert.Null(sede.Telefono);

        dto.Direccion = "<script>alert(1)</script>";
        await Assert.ThrowsAsync<ArgumentException>(() => service.CreateAsync(dto));
        mockRepo.Verify(r => r.AddAsync(It.IsAny<Sede>()), Times.Never);
    }

    [Fact]
    public async Task DeleteAsync_SedeSinHistorial_SeBorraDeVerdad()
    {
        var sede = new Sede { Id = 3, Nombre = "Sede Sur", Activo = true };
        var mockRepo = new Mock<ILocationRepository>();
        mockRepo.Setup(r => r.GetByIdAsync(3)).ReturnsAsync(sede);
        mockRepo.Setup(r => r.CountUsageAsync(3)).ReturnsAsync((0, 0));

        var service = new LocationService(mockRepo.Object);
        var deleted = await service.DeleteAsync(3);

        Assert.True(deleted);
        mockRepo.Verify(r => r.DeleteAsync(sede), Times.Once);
        mockRepo.Verify(r => r.UpdateAsync(It.IsAny<Sede>()), Times.Never);
    }

    [Theory]
    [InlineData(4, 0, "4 usuario(s) en su historial")]
    [InlineData(0, 2, "2 entrenamiento(s) en su historial")]
    [InlineData(1, 3, "1 usuario(s) y 3 entrenamiento(s)")]
    public async Task DeleteAsync_SedeConHistorial_SeRechazaYPideDesactivarla(int usuarios, int entrenamientos, string detalle)
    {
        var sede = new Sede { Id = 3, Nombre = "Sede Sur", Activo = false };
        var mockRepo = new Mock<ILocationRepository>();
        mockRepo.Setup(r => r.GetByIdAsync(3)).ReturnsAsync(sede);
        mockRepo.Setup(r => r.CountUsageAsync(3)).ReturnsAsync((usuarios, entrenamientos));
        var service = new LocationService(mockRepo.Object);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => service.DeleteAsync(3));

        Assert.Contains(detalle, ex.Message);
        Assert.Contains("Desactívela", ex.Message);
        mockRepo.Verify(r => r.DeleteAsync(It.IsAny<Sede>()), Times.Never);
    }

    [Fact]
    public async Task UnaSedeInexistente_NoSeBorraNiCambiaDeEstado()
    {
        var mockRepo = new Mock<ILocationRepository>();
        var service = new LocationService(mockRepo.Object);

        Assert.False(await service.DeleteAsync(99));
        Assert.Null(await service.SetStatusAsync(99, false));
        mockRepo.Verify(r => r.DeleteAsync(It.IsAny<Sede>()), Times.Never);
        mockRepo.Verify(r => r.UpdateAsync(It.IsAny<Sede>()), Times.Never);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task SetStatusAsync_ActivaYDesactivaUnaSedeComun(bool inicial, bool nuevo)
    {
        var sede = new Sede { Id = 3, Nombre = "Sede Sur", Activo = inicial };
        var mockRepo = new Mock<ILocationRepository>();
        mockRepo.Setup(r => r.GetByIdAsync(3)).ReturnsAsync(sede);
        var service = new LocationService(mockRepo.Object);

        var result = await service.SetStatusAsync(3, nuevo);

        Assert.NotNull(result);
        Assert.Equal(nuevo, result!.Activo);
        Assert.Equal(0, result.DeportistasTrasladados);
        Assert.Equal(nuevo, sede.Activo);
        Assert.Equal("Sede Sur", sede.Nombre);
        mockRepo.Verify(r => r.UpdateAsync(sede), Times.Once);
    }

    [Theory]
    [InlineData(1, "ESCUELA", 2, "CLUB")]
    [InlineData(2, "CLUB", 1, "ESCUELA")]
    public async Task LasModalidadesOficiales_NuncaSeEliminanPeroSeDesactivanTrasladandoALaOtra(
        int origenId,
        string origenNombre,
        int destinoId,
        string destinoNombre)
    {
        var origen = new Sede { Id = origenId, Nombre = origenNombre, Activo = true };
        var destino = new Sede { Id = destinoId, Nombre = destinoNombre, Activo = true };
        var mockRepo = new Mock<ILocationRepository>();
        mockRepo.Setup(r => r.GetByIdAsync(origenId)).ReturnsAsync(origen);
        mockRepo.Setup(r => r.GetByIdAsync(destinoId)).ReturnsAsync(destino);
        mockRepo.Setup(r => r.CountUsageAsync(origenId)).ReturnsAsync((0, 0));
        mockRepo.Setup(r => r.DeactivateAndTransferAthletesAsync(origen, destino))
            .Callback<Sede, Sede>((o, _) => o.Activo = false)
            .ReturnsAsync(6);

        var service = new LocationService(mockRepo.Object);

        var borrado = await Assert.ThrowsAsync<InvalidOperationException>(() => service.DeleteAsync(origenId));
        Assert.Contains("no se puede eliminar", borrado.Message);
        mockRepo.Verify(r => r.DeleteAsync(It.IsAny<Sede>()), Times.Never);

        var resultado = await service.SetStatusAsync(origenId, false);

        Assert.NotNull(resultado);
        Assert.False(resultado!.Activo);
        Assert.Equal(6, resultado.DeportistasTrasladados);
        Assert.Equal(destinoId, resultado.SedeDestinoId);
        Assert.Equal(destinoNombre, resultado.SedeDestinoNombre);
        mockRepo.Verify(r => r.DeactivateAndTransferAthletesAsync(origen, destino), Times.Once);
        Assert.True(new LocationDto { Id = origenId }.EsModalidadOficial);
        Assert.False(new LocationDto { Id = 3 }.EsModalidadOficial);
    }

    [Theory]
    [InlineData(1, "ESCUELA", 2, "CLUB")]
    [InlineData(2, "CLUB", 1, "ESCUELA")]
    public async Task SetStatusAsync_NoPermiteDesactivarAmbasSedesOficiales(
        int origenId,
        string origenNombre,
        int destinoId,
        string destinoNombre)
    {
        var origen = new Sede { Id = origenId, Nombre = origenNombre, Activo = true };
        var destinoInactivo = new Sede { Id = destinoId, Nombre = destinoNombre, Activo = false };
        var mockRepo = new Mock<ILocationRepository>();
        mockRepo.Setup(r => r.GetByIdAsync(origenId)).ReturnsAsync(origen);
        mockRepo.Setup(r => r.GetByIdAsync(destinoId)).ReturnsAsync(destinoInactivo);
        var service = new LocationService(mockRepo.Object);
        var dto = SedeValida();
        dto.Activo = false;

        var exPatch = await Assert.ThrowsAsync<InvalidOperationException>(() => service.SetStatusAsync(origenId, false));
        Assert.Contains("Siempre debe permanecer activa al menos una sede oficial", exPatch.Message);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateAsync(origenId, dto));
        Assert.True(origen.Activo);
        mockRepo.Verify(r => r.DeactivateAndTransferAthletesAsync(It.IsAny<Sede>(), It.IsAny<Sede>()), Times.Never);
    }

    [Fact]
    public async Task SetStatusAsync_ReactivarSedeOficial_NoDevuelveDeportistasAutomaticamente()
    {
        var escuela = new Sede { Id = 1, Nombre = "ESCUELA", Activo = false };
        var mockRepo = new Mock<ILocationRepository>();
        mockRepo.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(escuela);
        var service = new LocationService(mockRepo.Object);

        var resultado = await service.SetStatusAsync(1, true);

        Assert.NotNull(resultado);
        Assert.True(resultado!.Activo);
        Assert.Equal(0, resultado.DeportistasTrasladados);
        Assert.Null(resultado.SedeDestinoId);
        Assert.True(escuela.Activo);
        mockRepo.Verify(r => r.UpdateAsync(escuela), Times.Once);
        mockRepo.Verify(r => r.DeactivateAndTransferAthletesAsync(It.IsAny<Sede>(), It.IsAny<Sede>()), Times.Never);
    }

    [Fact]
    public void TransferAthleteToSede_RecalculaModalidadYCategoriaParaActivosEInactivos()
    {
        var hoy = new DateTime(2026, 12, 2, 10, 0, 0);
        var sedeClub = new Sede { Id = 2, Nombre = "CLUB", Activo = true };
        var sedeEscuela = new Sede { Id = 1, Nombre = "ESCUELA", Activo = true };

        var activoEscuela = new Usuario
        {
            Id = 10,
            Activo = true,
            SedeId = 1,
            Categoria = "AVANZADO",
            CategoriaAsignadaManualmente = true,
            FechaNacimiento = new DateTime(2014, 5, 10) // 12 años -> TRANSICION en CLUB
        };
        var inactivoClub = new Usuario
        {
            Id = 11,
            Activo = false,
            SedeId = 2,
            Categoria = "JUVENIL",
            CategoriaAsignadaManualmente = true,
            FechaNacimiento = new DateTime(2010, 3, 1)
        };

        SportifyCategoryRules.TransferAthleteToSede(activoEscuela, sedeClub, hoy);
        SportifyCategoryRules.TransferAthleteToSede(inactivoClub, sedeEscuela, hoy);

        Assert.Equal(2, activoEscuela.SedeId);
        Assert.Equal("TRANSICION", activoEscuela.Categoria);
        Assert.False(activoEscuela.CategoriaAsignadaManualmente);

        Assert.Equal(1, inactivoClub.SedeId);
        Assert.Equal("PRINCIPIANTE", inactivoClub.Categoria);
        Assert.False(inactivoClub.CategoriaAsignadaManualmente);
    }

    [Fact]
    public async Task LocationsController_SetStatus_DevuelveConteoYRegistraDetalleEnBitacora()
    {
        var mockService = new Mock<ILocationService>();
        mockService.Setup(s => s.SetStatusAsync(1, false)).ReturnsAsync(new LocationStatusResultDto
        {
            Id = 1,
            Nombre = "ESCUELA",
            Activo = false,
            DeportistasTrasladados = 4,
            SedeDestinoId = 2,
            SedeDestinoNombre = "CLUB"
        });
        var httpContext = new DefaultHttpContext();
        var controller = new LocationsController(mockService.Object)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext }
        };

        var actionResult = Assert.IsType<OkObjectResult>(await controller.SetStatus(1, false));
        var payload = Assert.IsType<LocationStatusResultDto>(actionResult.Value);

        Assert.Equal(4, payload.DeportistasTrasladados);
        Assert.Equal("DEACTIVATE", httpContext.Items[GlobalAuditMiddleware.ActionItemKey]);
        Assert.Contains("4 deportista(s) trasladado(s) a CLUB", httpContext.Items[GlobalAuditMiddleware.DetailItemKey]?.ToString());
    }
}
