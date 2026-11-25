using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Moq;
using Sportify.Application.DTOs.Common;
using Sportify.Application.DTOs.Evaluations;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Infrastructure.Persistence;

namespace Sportify.Tests.Services;

public class EvaluationServiceTests
{
    [Fact]
    public void Evaluaciones_DeUnaCompetenciaEliminada_NoSeListanNiSeCuentan()
    {
        using var context = new SportifyDbContext(
            new DbContextOptionsBuilder<SportifyDbContext>().UseMySQL("Server=localhost;Database=sin_conexion").Options);

        Assert.Contains("EliminadoEn", context.EvaluacionesCompetencia.ToQueryString());
    }

    [Fact]
    public async Task CreateAsync_UniqueInscripcion_PersistsEvaluationWithCurrentCoachId()
    {
        var mockRepo = RepoConInscripcion(EstadoInscripcion.CONFIRMADA);
        mockRepo.Setup(r => r.ExistsByInscripcionIdAsync(21)).ReturnsAsync(false);

        var service = new EvaluationService(mockRepo.Object);
        var (isSuccess, error, dto) = await service.CreateAsync(new SaveEvaluationDto
        {
            InscripcionId = 21,
            Puntaje = 9.2m,
            Posicion = 1,
            Desempeno = "Sobresaliente",
            Comentarios = "Excelente lectura táctica"
        }, currentUserId: 3);

        Assert.True(isSuccess);
        Assert.Equal(string.Empty, error);
        Assert.NotNull(dto);
        Assert.Equal(3, dto!.EvaluadoPorId);
        Assert.Equal(9.2m, dto.Puntaje);
    }

    private static Mock<IEvaluationRepository> RepoConInscripcion(EstadoInscripcion? estado)
    {
        var mockRepo = new Mock<IEvaluationRepository>();
        if (estado is not null)
        {
            mockRepo.Setup(r => r.GetInscripcionAsync(It.IsAny<int>()))
                .ReturnsAsync(new InscripcionCompetencia { Id = 21, UsuarioId = 4, Estado = estado.Value });
        }

        return mockRepo;
    }

    [Theory]
    [InlineData(null)]
    [InlineData(EstadoInscripcion.PENDIENTE)]
    [InlineData(EstadoInscripcion.CANCELADA)]
    public async Task CreateAsync_SinInscripcionConfirmada_NoSeEvalua(EstadoInscripcion? estado)
    {
        var mockRepo = RepoConInscripcion(estado);

        var (isSuccess, error, _) = await new EvaluationService(mockRepo.Object).CreateAsync(
            new SaveEvaluationDto { InscripcionId = 21, Puntaje = 9m, ObservacionPropia = "Muy bien" }, currentUserId: 3);

        Assert.False(isSuccess);
        Assert.Contains("confirmó su participación", error);
        mockRepo.Verify(r => r.AddAsync(It.IsAny<EvaluacionCompetencia>()), Times.Never);
    }

    [Theory]
    [InlineData("0", null, true)]
    [InlineData("10", 1, true)]
    [InlineData("8.5", 1000, true)]
    [InlineData("10.1", null, false)]
    [InlineData("150", null, false)]
    [InlineData("-1", null, false)]
    [InlineData("5", 0, false)]
    [InlineData("5", -3, false)]
    public void ElPuntajeVaDe0A10YLaPosicionDesde1(string puntaje, int? posicion, bool valido)
    {
        var dto = new SaveEvaluationDto
        {
            InscripcionId = 21,
            Puntaje = decimal.Parse(puntaje, CultureInfo.InvariantCulture),
            Posicion = posicion,
            ObservacionPropia = "Muy bien"
        };

        Assert.Equal(valido, Validator.TryValidateObject(dto, new ValidationContext(dto), null, true));
    }

    [Fact]
    public async Task CreateAsync_ExistingEvaluationForInscripcion_RejectsDuplicate()
    {
        var mockRepo = RepoConInscripcion(EstadoInscripcion.CONFIRMADA);
        mockRepo.Setup(r => r.ExistsByInscripcionIdAsync(21)).ReturnsAsync(true);

        var service = new EvaluationService(mockRepo.Object);
        var (isSuccess, error, dto) = await service.CreateAsync(new SaveEvaluationDto
        {
            InscripcionId = 21,
            Puntaje = 8.0m
        }, currentUserId: 3);

        Assert.False(isSuccess);
        Assert.Contains("ya tiene una evaluación", error);
        Assert.Null(dto);
    }

    [Fact]
    public async Task GetPagedAsync_ReturnsPagedEvaluationsWithMetadata()
    {
        var items = new List<EvaluacionCompetencia>
        {
            new()
            {
                Id = 1,
                InscripcionId = 21,
                Puntaje = 8.8m,
                EvaluadoPorId = 3,
                Inscripcion = new InscripcionCompetencia
                {
                    Usuario = new Usuario { Nombre = "Mario", Apellido = "Gómez" },
                    Competencia = new Competencia { Nombre = "Copa Norte" }
                }
            }
        };

        var mockRepo = new Mock<IEvaluationRepository>();
        mockRepo.Setup(r => r.GetPagedWithIncludesAsync(0, 10, 3)).ReturnsAsync((items, 1));

        var service = new EvaluationService(mockRepo.Object);
        var paged = await service.GetPagedAsync(new PaginationParams { Page = 1, PageSize = 10 }, evaluadoPorId: 3);

        Assert.Single(paged.Items);
        Assert.Equal(1, paged.TotalCount);
        Assert.Equal("Mario Gómez", paged.Items.First().UsuarioNombre);
    }

    [Fact]
    public async Task CreateAsync_PresetObservation1Of2_AssignsOfficialSkatingTextAndBlocksBothOrNeither()
    {
        var mockRepo = RepoConInscripcion(EstadoInscripcion.PAGO);
        mockRepo.Setup(r => r.ExistsByInscripcionIdAsync(It.IsAny<int>())).ReturnsAsync(false);

        var service = new EvaluationService(mockRepo.Object);
        Assert.Equal(10, service.GetPresetObservations().Count);

        // 1. Elegir opción predeterminada #3 (Perfeccionar trenzado en curva...)
        var (okPreset, _, evalPreset) = await service.CreateAsync(new SaveEvaluationDto
        {
            InscripcionId = 30,
            Puntaje = 9.5m,
            ObservacionPredeterminadaId = 3
        }, currentUserId: 3);

        Assert.True(okPreset);
        Assert.Equal("PREDETERMINADA", evalPreset!.TipoObservacion);
        Assert.Equal(3, evalPreset.ObservacionPredeterminadaId);
        Assert.Contains("trenzado en curva", evalPreset.Comentarios);

        // 2. Enviar AMBAS (predeterminada + propia) viola la regla excluyente 1 de 2
        var (okBoth, errBoth, _) = await service.CreateAsync(new SaveEvaluationDto
        {
            InscripcionId = 31,
            Puntaje = 8.5m,
            ObservacionPredeterminadaId = 1,
            ObservacionPropia = "Texto propio simultáneo no permitido"
        }, currentUserId: 3);

        Assert.False(okBoth);
        Assert.Contains("excluyente", errBoth, StringComparison.OrdinalIgnoreCase);

        // 3. No enviar NINGUNA viola la regla excluyente 1 de 2
        var (okNone, errNone, _) = await service.CreateAsync(new SaveEvaluationDto
        {
            InscripcionId = 32,
            Puntaje = 8.0m
        }, currentUserId: 3);

        Assert.False(okNone);
        Assert.Contains("1 de 2", errNone, StringComparison.OrdinalIgnoreCase);
    }
}
