using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Sportify.Api.Middlewares;
using Sportify.Application.DTOs.Audit;
using Sportify.Application.Interfaces;

namespace Sportify.Tests.Services;

public class GlobalAuditMiddlewareTests
{
    private static DefaultHttpContext BuildContext(string method, string path, params Claim[] claims)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.Path = path;
        if (claims.Length > 0)
            context.User = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
        return context;
    }

    private static (Mock<IAuditLogService> Audit, List<CreateAuditLogDto> Saved) BuildAudit()
    {
        var saved = new List<CreateAuditLogDto>();
        var audit = new Mock<IAuditLogService>();
        audit.Setup(a => a.RecordAsync(It.IsAny<CreateAuditLogDto>()))
            .Callback<CreateAuditLogDto>(saved.Add)
            .Returns(Task.CompletedTask);
        return (audit, saved);
    }

    [Fact]
    public async Task InvokeAsync_RegistraElRechazo403DeAuthorizeConElUsuarioAutenticado()
    {
        var (audit, saved) = BuildAudit();
        var context = BuildContext("GET", "/api/audit-logs",
            new Claim(ClaimTypes.NameIdentifier, "3"),
            new Claim(ClaimTypes.Email, "entrenador@sportify.com"),
            new Claim(ClaimTypes.Role, "ENTRENADOR"));

        var middleware = new GlobalAuditMiddleware(ctx =>
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }, NullLogger<GlobalAuditMiddleware>.Instance);

        await middleware.InvokeAsync(context, audit.Object);

        var log = Assert.Single(saved);
        Assert.Equal(403, log.CodigoEstado);
        Assert.Equal("ACCESS_DENIED", log.Accion);
        Assert.Equal(3, log.UsuarioId);
        Assert.Equal("ENTRENADOR", log.Rol);
        Assert.Equal("/api/audit-logs", log.Ruta);
    }

    [Fact]
    public async Task InvokeAsync_DistingueLaActivacionDeLaDesactivacion()
    {
        var (audit, saved) = BuildAudit();
        var middleware = new GlobalAuditMiddleware(ctx =>
        {
            ctx.Items[GlobalAuditMiddleware.ActionItemKey] = "DEACTIVATE";
            ctx.Response.StatusCode = StatusCodes.Status204NoContent;
            return Task.CompletedTask;
        }, NullLogger<GlobalAuditMiddleware>.Instance);

        await middleware.InvokeAsync(BuildContext("PATCH", "/api/users/12/status"), audit.Object);

        var log = Assert.Single(saved);
        Assert.Equal("DEACTIVATE", log.Accion);
        Assert.Equal("users", log.Entidad);
        Assert.Equal("12", log.EntidadId);
    }

    [Fact]
    public async Task InvokeAsync_UsaDetallePersonalizadoCuandoElControladorLoDejaEnItems()
    {
        var (audit, saved) = BuildAudit();
        var middleware = new GlobalAuditMiddleware(ctx =>
        {
            ctx.Items[GlobalAuditMiddleware.ActionItemKey] = "DEACTIVATE";
            ctx.Items[GlobalAuditMiddleware.DetailItemKey] = "Desactivación de sede ESCUELA (#1): 3 deportista(s) trasladado(s) a CLUB (#2).";
            ctx.Response.StatusCode = StatusCodes.Status200OK;
            return Task.CompletedTask;
        }, NullLogger<GlobalAuditMiddleware>.Instance);

        await middleware.InvokeAsync(BuildContext("PATCH", "/api/locations/1/status"), audit.Object);

        var log = Assert.Single(saved);
        Assert.Equal("DEACTIVATE", log.Accion);
        Assert.Contains("3 deportista(s) trasladado(s)", log.Detalle);
    }

    [Fact]
    public async Task InvokeAsync_LoginExitoso_GuardaQuienInicioSesion()
    {
        var (audit, saved) = BuildAudit();
        var context = BuildContext("POST", "/api/auth/login");

        var middleware = new GlobalAuditMiddleware(ctx =>
        {
            ctx.Items[GlobalAuditMiddleware.LoginEmailItemKey] = "admin@sportify.com";
            ctx.Items[GlobalAuditMiddleware.LoginUserIdItemKey] = 1;
            ctx.Items[GlobalAuditMiddleware.LoginRoleItemKey] = "ADMIN";
            ctx.Response.StatusCode = StatusCodes.Status200OK;
            return Task.CompletedTask;
        }, NullLogger<GlobalAuditMiddleware>.Instance);

        await middleware.InvokeAsync(context, audit.Object);

        var log = Assert.Single(saved);
        Assert.Equal("LOGIN", log.Accion);
        Assert.Equal(1, log.UsuarioId);
        Assert.Equal("admin@sportify.com", log.UsuarioCorreo);
        Assert.Equal("ADMIN", log.Rol);
    }

    [Fact]
    public async Task InvokeAsync_LoginFallido_GuardaElCorreoIntentadoSinUsuario()
    {
        var (audit, saved) = BuildAudit();
        var context = BuildContext("POST", "/api/auth/login");

        var middleware = new GlobalAuditMiddleware(ctx =>
        {
            ctx.Items[GlobalAuditMiddleware.LoginEmailItemKey] = "  intruso@correo.com ";
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }, NullLogger<GlobalAuditMiddleware>.Instance);

        await middleware.InvokeAsync(context, audit.Object);

        var log = Assert.Single(saved);
        Assert.Equal("LOGIN_FAILED", log.Accion);
        Assert.Null(log.UsuarioId);
        Assert.Equal("intruso@correo.com", log.UsuarioCorreo);
        Assert.Equal("ANONIMO", log.Rol);
        Assert.Equal(401, log.CodigoEstado);
    }

    [Fact]
    public async Task InvokeAsync_ExcepcionNoManejada_RegistraUn500YLaPropaga()
    {
        var (audit, saved) = BuildAudit();
        var context = BuildContext("DELETE", "/api/memberships/7",
            new Claim(ClaimTypes.NameIdentifier, "1"),
            new Claim(ClaimTypes.Role, "ADMIN"));

        var middleware = new GlobalAuditMiddleware(
            _ => throw new InvalidCastException("falla inesperada"),
            NullLogger<GlobalAuditMiddleware>.Instance);

        await Assert.ThrowsAsync<InvalidCastException>(() => middleware.InvokeAsync(context, audit.Object));

        var log = Assert.Single(saved);
        Assert.Equal(500, log.CodigoEstado);
        Assert.Equal("DELETE", log.Accion);
        Assert.Equal("7", log.EntidadId);
    }

    [Fact]
    public async Task InvokeAsync_RutaMuyLarga_SeRecortaAlLargoDeLaColumna()
    {
        var (audit, saved) = BuildAudit();
        var context = BuildContext("POST", "/api/payments/" + new string('a', 600));

        var middleware = new GlobalAuditMiddleware(ctx =>
        {
            ctx.Response.StatusCode = StatusCodes.Status404NotFound;
            return Task.CompletedTask;
        }, NullLogger<GlobalAuditMiddleware>.Instance);

        await middleware.InvokeAsync(context, audit.Object);

        var log = Assert.Single(saved);
        Assert.Equal(300, log.Ruta.Length);
        Assert.True(log.Detalle.Length <= 1000);
    }

    [Theory]
    [InlineData("GET", "/api/users", 403, true)]
    [InlineData("GET", "/api/audit-logs", 401, true)]
    [InlineData("GET", "/api/plans", 200, false)]
    [InlineData("GET", "/api/health", 403, false)]
    public void ShouldAudit_SiempreRegistraLosRechazos401Y403(string method, string path, int status, bool expected)
    {
        Assert.Equal(expected, GlobalAuditMiddleware.ShouldAudit(method, path, status));
    }
}
