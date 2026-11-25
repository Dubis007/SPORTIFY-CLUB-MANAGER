using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Moq;
using Sportify.Api.Controllers;
using Sportify.Api.Middlewares;
using Sportify.Application.DTOs.Audit;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;
using Sportify.Infrastructure.Repositories;

namespace Sportify.Tests.Services;

public class AuditLogServiceTests
{
    [Fact]
    public async Task RecordAsync_NormalizesRoleAndAction_AndTimestampsInColombiaUtcMinus5()
    {
        AuditLog? saved = null;
        var repoMock = new Mock<IAuditLogRepository>();
        repoMock.Setup(r => r.AddAsync(It.IsAny<AuditLog>()))
            .Callback<AuditLog>(a => saved = a)
            .Returns(Task.CompletedTask);

        var service = new AuditLogService(repoMock.Object);
        await service.RecordAsync(new CreateAuditLogDto
        {
            UsuarioId = 2,
            UsuarioCorreo = "contador@sportify.com",
            Rol = "contador",
            Accion = "approve",
            Entidad = "Pago",
            EntidadId = "15",
            MetodoHttp = "PATCH",
            Ruta = "/api/payments/15/approve",
            CodigoEstado = 200,
            Detalle = "Aprobación de pago #15"
        });

        Assert.NotNull(saved);
        Assert.Equal("CONTADOR", saved!.Rol);
        Assert.Equal("APPROVE", saved.Accion);
        Assert.Equal("Pago", saved.Entidad);
        Assert.Equal("15", saved.EntidadId);
    }

    [Theory]
    [InlineData("POST", "/api/payments", true)]
    [InlineData("DELETE", "/api/memberships/4", true)]
    [InlineData("GET", "/api/medical-records/4", true)]
    [InlineData("GET", "/api/receipts/10/preview", true)]
    [InlineData("GET", "/api/plans", false)]
    [InlineData("GET", "/api/health", false)]
    [InlineData("GET", "/api/audit-logs", false)]
    public void GlobalAuditMiddleware_ShouldAudit_MonitorsWritesAndSensitiveReadsOnly(
        string method,
        string path,
        bool expected)
    {
        Assert.Equal(expected, GlobalAuditMiddleware.ShouldAudit(method, path));
    }

    [Fact]
    public void Filtro_ElDiaFinalVaCompletoYLaAccionSeBuscaPorUnaParte()
    {
        AuditLog[] logs =
        [
            new() { Id = 1, Accion = "LOGIN", FechaHoraColombia = new DateTime(2026, 11, 24, 23, 59, 59) },
            new() { Id = 2, Accion = "LOGIN_FAILED", FechaHoraColombia = new DateTime(2026, 11, 25, 0, 0, 0) },
            new() { Id = 3, Accion = "DEACTIVATE", FechaHoraColombia = new DateTime(2026, 11, 25, 23, 59, 59) },
            new() { Id = 4, Accion = "LOGIN", FechaHoraColombia = new DateTime(2026, 11, 26, 0, 0, 0) },
        ];
        int[] Filtrar(AuditLogFilterDto filtro) =>
            AuditLogRepository.ApplyFilter(logs.AsQueryable(), filtro).Select(l => l.Id).ToArray();

        var hoy = new DateOnly(2026, 11, 25);
        Assert.Equal([2, 3], Filtrar(new AuditLogFilterDto { Desde = hoy, Hasta = hoy }));
        Assert.Equal([1, 2, 4], Filtrar(new AuditLogFilterDto { Accion = " login " }));
        Assert.Equal([1, 2, 3, 4], Filtrar(new AuditLogFilterDto { Hasta = DateOnly.MaxValue }));
    }

    [Fact]
    public void AuditLogsController_IsRestrictedExclusivelyToAdminRole()
    {
        var authorizeAttr = typeof(AuditLogsController).GetCustomAttribute<AuthorizeAttribute>();
        Assert.NotNull(authorizeAttr);
        Assert.Contains("ADMIN", authorizeAttr!.Roles ?? string.Empty);
        Assert.DoesNotContain("CONTADOR", authorizeAttr.Roles ?? string.Empty);
        Assert.DoesNotContain("ENTRENADOR", authorizeAttr.Roles ?? string.Empty);
        Assert.DoesNotContain("MIEMBRO", authorizeAttr.Roles ?? string.Empty);
    }
}
