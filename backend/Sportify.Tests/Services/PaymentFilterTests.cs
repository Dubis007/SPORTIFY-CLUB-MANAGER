using System.ComponentModel.DataAnnotations;
using Sportify.Application.DTOs.Payments;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Infrastructure.Repositories;

namespace Sportify.Tests.Services;

/// <summary>HU-CONT-01: el contador encuentra todos los pagos pendientes, no solo los de la página que ve.</summary>
public class PaymentFilterTests
{
    private static readonly Usuario Ana = new() { Nombre = "Ana", Apellido = "Alarcón", NumeroDocumento = "1010200301" };
    private static readonly Usuario Bruno = new() { Nombre = "Bruno", Apellido = "Bernal", NumeroDocumento = "1010200302" };

    private static readonly Pago[] Pagos =
    [
        new() { Id = 7, Usuario = Ana, Estado = EstadoPago.PENDIENTE, FechaPago = new DateTime(2026, 11, 1, 8, 0, 0) },
        new() { Id = 8, Usuario = Ana, Estado = EstadoPago.APROBADO, FechaPago = new DateTime(2026, 11, 24, 23, 59, 59) },
        new() { Id = 9, Usuario = Bruno, Estado = EstadoPago.RECHAZADO, FechaPago = new DateTime(2026, 11, 25, 0, 0, 0) },
        new() { Id = 302, Usuario = Bruno, Estado = EstadoPago.APROBADO, FechaPago = new DateTime(2026, 11, 25, 9, 0, 0) },
    ];

    private static int[] Filtrar(PaymentFilterDto filtro) =>
        PaymentRepository.ApplyFilter(Pagos.AsQueryable(), filtro).Select(p => p.Id).ToArray();

    [Fact]
    public void SinFiltros_TraeTodos()
    {
        Assert.Equal([7, 8, 9, 302], Filtrar(new PaymentFilterDto { Buscar = "  " }));
    }

    [Fact]
    public void PorEstado()
    {
        Assert.Equal([7], Filtrar(new PaymentFilterDto { Estado = EstadoPago.PENDIENTE }));
        Assert.Equal([9], Filtrar(new PaymentFilterDto { Estado = EstadoPago.RECHAZADO }));
    }

    [Theory]
    [InlineData("Ana Alarcón", new[] { 7, 8 })]
    [InlineData(" Bernal ", new[] { 9, 302 })]
    [InlineData("1010200301", new[] { 7, 8 })]
    [InlineData("#9", new[] { 9 })]
    // El número del pago o una parte del documento
    [InlineData("302", new[] { 9, 302 })]
    [InlineData("Zoe", new int[0])]
    public void PorNombreDocumentoONumeroDelPago(string texto, int[] esperados)
    {
        Assert.Equal(esperados, Filtrar(new PaymentFilterDto { Buscar = texto }));
    }

    [Fact]
    public void PorFechas_ElDiaFinalVaCompleto()
    {
        var ayer = new DateOnly(2026, 11, 24);

        Assert.Equal([8], Filtrar(new PaymentFilterDto { Desde = ayer, Hasta = ayer }));
        Assert.Equal([9, 302], Filtrar(new PaymentFilterDto { Desde = ayer.AddDays(1) }));
        Assert.Equal([7, 8], Filtrar(new PaymentFilterDto { Hasta = ayer }));
        Assert.Equal([7, 8, 9, 302], Filtrar(new PaymentFilterDto { Hasta = DateOnly.MaxValue }));
    }

    [Fact]
    public void LosFiltrosSeSuman()
    {
        Assert.Equal([302], Filtrar(new PaymentFilterDto { Buscar = "Bruno", Estado = EstadoPago.APROBADO, Desde = new DateOnly(2026, 11, 25) }));
    }

    [Fact]
    public void UnEstadoQueNoExisteOUnTextoLarguisimo_NoPasan()
    {
        static bool Valido(PaymentFilterDto f) => Validator.TryValidateObject(f, new ValidationContext(f), null, true);

        Assert.True(Valido(new PaymentFilterDto { Estado = EstadoPago.APROBADO, Buscar = new string('a', 100) }));
        Assert.False(Valido(new PaymentFilterDto { Estado = (EstadoPago)9 }));
        Assert.False(Valido(new PaymentFilterDto { Buscar = new string('a', 101) }));
    }
}
