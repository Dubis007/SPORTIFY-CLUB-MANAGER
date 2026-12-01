using System.ComponentModel.DataAnnotations;
using Moq;
using Sportify.Application.DTOs.Locations;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;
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
        Assert.False(await service.SetStatusAsync(99, false));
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

        Assert.True(await service.SetStatusAsync(3, nuevo));

        Assert.Equal(nuevo, sede.Activo);
        Assert.Equal("Sede Sur", sede.Nombre);
        mockRepo.Verify(r => r.UpdateAsync(sede), Times.Once);
    }

    [Theory]
    [InlineData(1, "ESCUELA")]
    [InlineData(2, "CLUB")]
    public async Task LasModalidadesOficiales_NoSeDesactivanNiSeEliminan(int id, string nombre)
    {
        var sede = new Sede { Id = id, Nombre = nombre, Activo = true };
        var mockRepo = new Mock<ILocationRepository>();
        mockRepo.Setup(r => r.GetByIdAsync(id)).ReturnsAsync(sede);
        mockRepo.Setup(r => r.CountUsageAsync(id)).ReturnsAsync((0, 0));
        var service = new LocationService(mockRepo.Object);
        var dto = SedeValida();
        dto.Activo = false;

        var borrado = await Assert.ThrowsAsync<InvalidOperationException>(() => service.DeleteAsync(id));
        Assert.Contains("no se puede eliminar", borrado.Message);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SetStatusAsync(id, false));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateAsync(id, dto));
        Assert.True(sede.Activo);
        Assert.Equal(nombre, sede.Nombre);
        mockRepo.Verify(r => r.UpdateAsync(It.IsAny<Sede>()), Times.Never);
        mockRepo.Verify(r => r.DeleteAsync(It.IsAny<Sede>()), Times.Never);

        Assert.True(await service.SetStatusAsync(id, true));
        dto.Activo = true;
        var actualizada = await service.UpdateAsync(id, dto);
        Assert.True(actualizada!.EsModalidadOficial);
        Assert.False(new LocationDto { Id = 3 }.EsModalidadOficial);
    }
}
