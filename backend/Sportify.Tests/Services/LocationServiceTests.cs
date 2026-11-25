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
    public async Task DeleteAsync_ExistingLocation_PerformsSoftDeactivation()
    {
        var sede = new Sede { Id = 3, Nombre = "Sede Sur", Activo = true };
        var mockRepo = new Mock<ILocationRepository>();
        mockRepo.Setup(r => r.GetByIdAsync(3)).ReturnsAsync(sede);

        var service = new LocationService(mockRepo.Object);
        var deleted = await service.DeleteAsync(3);

        Assert.True(deleted);
        Assert.False(sede.Activo);
        mockRepo.Verify(r => r.UpdateAsync(sede), Times.Once);
    }

    [Theory]
    [InlineData(1, "ESCUELA")]
    [InlineData(2, "CLUB")]
    public async Task LasModalidadesOficiales_NoSeDesactivan(int id, string nombre)
    {
        var sede = new Sede { Id = id, Nombre = nombre, Activo = true };
        var mockRepo = new Mock<ILocationRepository>();
        mockRepo.Setup(r => r.GetByIdAsync(id)).ReturnsAsync(sede);
        var service = new LocationService(mockRepo.Object);
        var dto = SedeValida();
        dto.Activo = false;

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.DeleteAsync(id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateAsync(id, dto));
        Assert.True(sede.Activo);
        Assert.Equal(nombre, sede.Nombre);
        mockRepo.Verify(r => r.UpdateAsync(It.IsAny<Sede>()), Times.Never);

        dto.Activo = true;
        var actualizada = await service.UpdateAsync(id, dto);
        Assert.True(actualizada!.EsModalidadOficial);
        Assert.False(new LocationDto { Id = 3 }.EsModalidadOficial);
    }
}
