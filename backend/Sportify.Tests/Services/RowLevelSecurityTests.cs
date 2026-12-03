using Microsoft.EntityFrameworkCore;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Infrastructure.Persistence;
using Sportify.Infrastructure.Security;

namespace Sportify.Tests.Services;

public class RowLevelSecurityTests
{
    private static SportifyDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<SportifyDbContext>()
            .UseMySQL("Server=localhost;Database=sportify_rls_test;Uid=root;Pwd=;")
            .Options;
        return new SportifyDbContext(options);
    }

    [Fact]
    public void TenantRlsContext_WhenEnabledForMember_PropagatesTenantAndMemberScopeToDbContext()
    {
        var rlsContext = new TenantRlsContext();
        using var dbContext = CreateContext();

        try
        {
            rlsContext.EnableRls(tenantId: 1, userId: 4, role: "MIEMBRO");

            Assert.True(dbContext.IsRlsActive);
            Assert.True(dbContext.IsMemberScoped);
            Assert.Equal(1, dbContext.CurrentTenantId);
            Assert.Equal(4, dbContext.CurrentUserId);
        }
        finally
        {
            rlsContext.DisableRls();
        }

        Assert.False(dbContext.IsRlsActive);
        Assert.Null(dbContext.CurrentTenantId);
    }

    [Fact]
    public void RlsQueryFilter_MultiTenantIsolation_FiltersOutRecordsFromOtherTenants()
    {
        using var dbContext = CreateContext();
        dbContext.ConfigureRls(tenantId: 1, userId: 1, role: "ADMIN");

        var entrenamientos = new List<Entrenamiento>
        {
            new() { Id = 1, SedeId = 1, Titulo = "Funcional Norte", EliminadoEn = null },
            new() { Id = 2, SedeId = 2, Titulo = "Funcional Sur", EliminadoEn = null },
            new() { Id = 3, SedeId = 1, Titulo = "Eliminado Norte", EliminadoEn = DateTime.UtcNow }
        };

        var visibles = entrenamientos
            .Where(e => e.EliminadoEn == null
                && (!dbContext.IsRlsActive || dbContext.CurrentTenantId == null || e.SedeId == dbContext.CurrentTenantId))
            .ToList();

        var unico = Assert.Single(visibles);
        Assert.Equal(1, unico.Id);
        Assert.Equal(1, unico.SedeId);
    }

    [Fact]
    public void RlsQueryFilter_MemberScopeIsolation_RestrictsPaymentsToAuthenticatedMemberAndTenant()
    {
        using var dbContext = CreateContext();
        dbContext.ConfigureRls(tenantId: 1, userId: 4, role: "MIEMBRO");

        var pagos = new List<Pago>
        {
            new()
            {
                Id = 10,
                UsuarioId = 4,
                MontoCOP = 120_000m,
                Estado = EstadoPago.APROBADO,
                Usuario = new Usuario { Id = 4, SedeId = 1 }
            },
            new()
            {
                Id = 11,
                UsuarioId = 5, // Otro socio de la misma sede
                MontoCOP = 120_000m,
                Estado = EstadoPago.APROBADO,
                Usuario = new Usuario { Id = 5, SedeId = 1 }
            },
            new()
            {
                Id = 12,
                UsuarioId = 4, // Otra sede/tenant
                MontoCOP = 50_000m,
                Estado = EstadoPago.PENDIENTE,
                Usuario = new Usuario { Id = 4, SedeId = 2 }
            }
        };

        var visibles = pagos
            .Where(p => p.EliminadoEn == null
                && (!dbContext.IsRlsActive || !dbContext.IsMemberScoped || dbContext.CurrentUserId == null || p.UsuarioId == dbContext.CurrentUserId)
                && (!dbContext.IsRlsActive || dbContext.CurrentTenantId == null || p.Usuario.SedeId == dbContext.CurrentTenantId))
            .ToList();

        var pagoVisible = Assert.Single(visibles);
        Assert.Equal(10, pagoVisible.Id);
        Assert.Equal(4, pagoVisible.UsuarioId);
    }

    [Fact]
    public void TenantRlsContext_WhenEnabledWithClubId_PropagatesClubAndSuperAdminScope()
    {
        var rlsContext = new TenantRlsContext();
        using var dbContext = CreateContext();

        try
        {
            rlsContext.EnableRls(tenantId: null, userId: 5, role: "SUPERADMIN", clubId: 2);

            Assert.True(dbContext.IsRlsActive);
            Assert.True(rlsContext.IsSuperAdmin);
            Assert.Equal(2, dbContext.CurrentClubId);
            Assert.Null(dbContext.CurrentTenantId);
        }
        finally
        {
            rlsContext.DisableRls();
        }

        Assert.False(dbContext.IsRlsActive);
        Assert.Null(dbContext.CurrentClubId);
    }

    [Fact]
    public void RlsQueryFilter_MultiClubIsolation_SeparatesHormiguerosFromPanterasAndHidesSuperAdmin()
    {
        using var dbContext = CreateContext();
        dbContext.ConfigureRls(tenantId: null, userId: 20, role: "ADMIN", clubId: 2); // Hormigueros

        var usuarios = new List<Usuario>
        {
            new() { Id = 5, ClubId = null, Nombre = "Super", Correo = "superadmin@sportify.com" },
            new() { Id = 20, ClubId = 2, Nombre = "Admin Hormigueros", Correo = "admin.hormigueros@sportify.test" },
            new() { Id = 21, ClubId = 2, Nombre = "Atleta Hormigueros", Correo = "atleta.hormigueros@sportify.test" },
            new() { Id = 30, ClubId = 3, Nombre = "Admin Panteras", Correo = "admin.panteras@sportify.test" }
        };

        var planes = new List<PlanMembresia>
        {
            new() { Id = 101, ClubId = 2, Nombre = "Plan Hormigueros", PrecioCOP = 70_000m },
            new() { Id = 102, ClubId = 3, Nombre = "Plan Panteras", PrecioCOP = 85_000m }
        };

        var usuariosVisibles = usuarios
            .Where(u => (!dbContext.IsRlsActive || dbContext.CurrentClubId == null || u.ClubId == dbContext.CurrentClubId)
                     && (!dbContext.IsRlsActive || dbContext.CurrentTenantId == null || u.SedeId == dbContext.CurrentTenantId))
            .ToList();

        var planesVisibles = planes
            .Where(p => !dbContext.IsRlsActive || dbContext.CurrentClubId == null || p.ClubId == dbContext.CurrentClubId)
            .ToList();

        Assert.Equal([20, 21], usuariosVisibles.Select(u => u.Id).ToArray());
        var planUnico = Assert.Single(planesVisibles);
        Assert.Equal("Plan Hormigueros", planUnico.Nombre);
    }

    [Fact]
    public void SportifyCategoryRules_MultiClubOfficialSedes_DistinguishesOfficialAndCustomLocationsPerClub()
    {
        var panterasEscuela = new Sede { Id = 10, ClubId = 3, CodigoOficial = "ESCUELA", Nombre = "Panteras Escuela" };
        var panterasClub = new Sede { Id = 11, ClubId = 3, CodigoOficial = "CLUB", Nombre = "Panteras Competitivo" };
        var panterasNorte = new Sede { Id = 12, ClubId = 3, CodigoOficial = null, Nombre = "Cancha Auxiliar Norte" };

        Assert.True(Sportify.Domain.Rules.SportifyCategoryRules.IsOfficialSede(panterasEscuela));
        Assert.True(Sportify.Domain.Rules.SportifyCategoryRules.IsOfficialSede(panterasClub));
        Assert.False(Sportify.Domain.Rules.SportifyCategoryRules.IsOfficialSede(panterasNorte));
        Assert.Equal("CLUB", Sportify.Domain.Rules.SportifyCategoryRules.GetOtherOfficialCode(panterasEscuela));
        Assert.Equal("ESCUELA", Sportify.Domain.Rules.SportifyCategoryRules.GetOtherOfficialCode(panterasClub));

        var atleta = new Usuario
        {
            Id = 50,
            ClubId = 3,
            SedeId = panterasEscuela.Id,
            Sede = panterasEscuela,
            Categoria = "INTERMEDIO",
            CategoriaAsignadaManualmente = true,
            FechaNacimiento = new DateTime(2012, 5, 10)
        };

        Sportify.Domain.Rules.SportifyCategoryRules.TransferAthleteToSede(atleta, panterasClub, new DateTime(2026, 12, 3));
        Assert.Equal(panterasClub.Id, atleta.SedeId);
        Assert.Equal("PREJUVENIL", atleta.Categoria);
        Assert.False(atleta.CategoriaAsignadaManualmente);
    }

    [Fact]
    public void Club_EvaluarEstadoComercial_EvaluatesActiveExpiringGraceOverdueAndSuspended()
    {
        var hoy = new DateTime(2026, 12, 3);
        var club = new Club
        {
            Id = 2,
            Nombre = "Hormigueros",
            Codigo = "hormigueros",
            Activo = true,
            EstadoLicencia = Club.EstadoActivo,
            DiasGracia = 5,
            FechaVencimientoLicencia = hoy.AddDays(20)
        };

        Assert.True(club.EstaOperativo);
        Assert.Equal("ACTIVO", club.EvaluarEstadoComercial(hoy));

        club.FechaVencimientoLicencia = hoy.AddDays(4);
        Assert.Equal("POR_VENCER", club.EvaluarEstadoComercial(hoy));

        club.FechaVencimientoLicencia = hoy.AddDays(-3);
        Assert.Equal("EN_PERIODO_GRACIA", club.EvaluarEstadoComercial(hoy));

        club.FechaVencimientoLicencia = hoy.AddDays(-8);
        Assert.Equal("MORA_VENCIDA", club.EvaluarEstadoComercial(hoy));

        club.Activo = false;
        club.EstadoLicencia = Club.EstadoSuspendidoPago;
        Assert.False(club.EstaOperativo);
        Assert.Equal(Club.EstadoSuspendidoPago, club.EvaluarEstadoComercial(hoy));
    }
}
