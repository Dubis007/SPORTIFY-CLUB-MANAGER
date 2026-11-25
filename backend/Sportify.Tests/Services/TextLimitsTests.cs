using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Sportify.Application.DTOs.Locations;
using Sportify.Application.DTOs.MedicalRecords;
using Sportify.Application.DTOs.Payments;
using Sportify.Application.DTOs.Trainings;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Infrastructure.Persistence;
using Sportify.Infrastructure.Security;

namespace Sportify.Tests.Services;

/// <summary>
/// Un texto cifrado ocupa más que el original. Los que no caben en su columna los recorta MariaDB sin avisar y ya no se
/// pueden descifrar, así que el límite de entrada tiene que garantizar que quepan.
/// </summary>
public class TextLimitsTests
{
    private static int Limite(Type dto, string propiedad) =>
        dto.GetProperty(propiedad)!.GetCustomAttribute<MaxLengthAttribute>()?.Length
        ?? throw new InvalidOperationException($"{dto.Name}.{propiedad} no tiene límite de longitud.");

    [Theory]
    [InlineData(typeof(MarkAttendanceDto), nameof(MarkAttendanceDto.Observaciones), typeof(Asistencia), nameof(Asistencia.Observaciones))]
    [InlineData(typeof(RejectPaymentDto), nameof(RejectPaymentDto.ComentarioRechazo), typeof(Pago), nameof(Pago.ComentarioRechazo))]
    [InlineData(typeof(SaveLocationDto), nameof(SaveLocationDto.Direccion), typeof(Sede), nameof(Sede.Direccion))]
    [InlineData(typeof(SaveLocationDto), nameof(SaveLocationDto.Telefono), typeof(Sede), nameof(Sede.Telefono))]
    [InlineData(typeof(SaveMedicalRecordDto), nameof(SaveMedicalRecordDto.Identificacion), typeof(FichaMedica), nameof(FichaMedica.Identificacion))]
    [InlineData(typeof(SaveMedicalRecordDto), nameof(SaveMedicalRecordDto.TipoSangre), typeof(FichaMedica), nameof(FichaMedica.TipoSangre))]
    [InlineData(typeof(SaveMedicalRecordDto), nameof(SaveMedicalRecordDto.Eps), typeof(FichaMedica), nameof(FichaMedica.Eps))]
    [InlineData(typeof(SaveMedicalRecordDto), nameof(SaveMedicalRecordDto.PolizaSeguro), typeof(FichaMedica), nameof(FichaMedica.PolizaSeguro))]
    [InlineData(typeof(GuardianDto), nameof(GuardianDto.Telefono), typeof(Acudiente), nameof(Acudiente.Telefono))]
    [InlineData(typeof(GuardianDto), nameof(GuardianDto.Identificacion), typeof(Acudiente), nameof(Acudiente.Identificacion))]
    [InlineData(typeof(GuardianDto), nameof(GuardianDto.TipoSangre), typeof(Acudiente), nameof(Acudiente.TipoSangre))]
    public void ElTextoMasLargoPermitido_CabeCifradoEnSuColumna(Type dto, string campo, Type entidad, string propiedad)
    {
        using var context = new SportifyDbContext(
            new DbContextOptionsBuilder<SportifyDbContext>().UseMySQL("Server=127.0.0.1;Database=sin_conexion;").Options);
        var columna = context.Model.FindEntityType(entidad)!.FindProperty(propiedad)!;

        // La ñ y las tildes ocupan dos bytes: es el caso más largo de un texto en español
        var cifrado = AesSensitiveDataProtector.EncryptStatic(new string('ñ', Limite(dto, campo)));

        Assert.True(cifrado.Length <= columna.GetMaxLength(),
            $"{entidad.Name}.{propiedad}: {cifrado.Length} caracteres cifrados en una columna de {columna.GetMaxLength()}");
    }

    [Fact]
    public void LosTextosDePagosYLiquidacion_TienenLimiteYElMensajeEnEspanol()
    {
        static List<string> Errores(object dto)
        {
            var resultados = new List<ValidationResult>();
            Validator.TryValidateObject(dto, new ValidationContext(dto), resultados, true);
            return resultados.Select(r => r.ErrorMessage!).ToList();
        }

        Assert.Equal(
            ["El comentario no puede superar los 300 caracteres"],
            Errores(new RejectPaymentDto { ComentarioRechazo = new string('m', 301) }));
        Assert.Equal(
            ["La descripción del concepto no puede superar los 300 caracteres"],
            Errores(new ManualPaymentDto { UsuarioId = 4, MontoCOP = 50_000m, DescripcionConcepto = new string('c', 301) }));
        Assert.Equal(
            ["El tipo de pago no es válido"],
            Errores(new CreatePaymentDto { MontoCOP = 50_000m, TipoPago = (TipoPago)99 }));
        Assert.Equal(
            ["La observación no puede superar los 500 caracteres"],
            Errores(new SettleMonthlyAttendanceDto { UsuarioId = 4, Anio = 2026, Mes = 11, Observacion = new string('o', 501) }));
        Assert.Contains(
            "La EPS no puede superar los 150 caracteres",
            Errores(new SaveMedicalRecordDto { Apellidos = "Pérez", Identificacion = "1", TipoSangre = "O+", Eps = new string('e', 151) }));
    }
}
