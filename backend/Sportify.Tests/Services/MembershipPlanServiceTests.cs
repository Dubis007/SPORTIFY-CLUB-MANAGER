using Moq;
using Sportify.Application.DTOs.MembershipPlans;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;

namespace Sportify.Tests.Services;

public class MembershipPlanServiceTests
{
    private static SaveMembershipPlanDto PlanValido(bool activo = true) => new()
    {
        Nombre = "Plan Básico",
        Descripcion = "Acceso a instalaciones básicas",
        PrecioCOP = 50_000m,
        DuracionDias = 30,
        Activo = activo
    };

    [Fact]
    public async Task CreateAsync_ValidPlan_ReturnsMappedPlanDto()
    {
        var mockRepo = new Mock<IMembershipPlanRepository>();
        mockRepo.Setup(r => r.AddAsync(It.IsAny<PlanMembresia>()))
            .ReturnsAsync((PlanMembresia p) =>
            {
                p.Id = 5;
                return p;
            });

        var service = new MembershipPlanService(mockRepo.Object);
        var created = await service.CreateAsync(new SaveMembershipPlanDto
        {
            Nombre = "Plan Trimestral Alto Rendimiento",
            Descripcion = "Acceso ilimitado a sesiones",
            PrecioCOP = 320000m,
            DuracionDias = 90,
            Activo = true
        });

        Assert.Equal(5, created.Id);
        Assert.Equal(320000m, created.PrecioCOP);
        Assert.Equal(90, created.DuracionDias);
    }

    [Fact]
    public async Task DeleteAsync_MissingPlan_ReturnsFalse()
    {
        var mockRepo = new Mock<IMembershipPlanRepository>();
        mockRepo.Setup(r => r.GetByIdAsync(99)).ReturnsAsync((PlanMembresia?)null);

        var service = new MembershipPlanService(mockRepo.Object);
        var deleted = await service.DeleteAsync(99);

        Assert.False(deleted);
    }

    [Fact]
    public async Task UnPlanInexistente_NoSeBorraNiCambiaDeEstado()
    {
        var mockRepo = new Mock<IMembershipPlanRepository>();
        var service = new MembershipPlanService(mockRepo.Object);

        Assert.False(await service.SetStatusAsync(99, false));
        Assert.Null(await service.UpdateAsync(99, PlanValido()));
        mockRepo.Verify(r => r.DeleteAsync(It.IsAny<PlanMembresia>()), Times.Never);
        mockRepo.Verify(r => r.UpdateAsync(It.IsAny<PlanMembresia>()), Times.Never);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DeleteAsync_PlanSinMembresias_SeBorraDeVerdadSiQuedaOtroActivo(bool activo)
    {
        var plan = new PlanMembresia { Id = 3, Nombre = "Plan Trimestral", Activo = activo };
        var mockRepo = new Mock<IMembershipPlanRepository>();
        mockRepo.Setup(r => r.GetByIdAsync(3)).ReturnsAsync(plan);
        mockRepo.Setup(r => r.CountMembershipsAsync(3)).ReturnsAsync(0);
        mockRepo.Setup(r => r.HasOtherActivePlanAsync(3)).ReturnsAsync(true);

        var service = new MembershipPlanService(mockRepo.Object);

        Assert.True(await service.DeleteAsync(3));
        mockRepo.Verify(r => r.DeleteAsync(plan), Times.Once);
        mockRepo.Verify(r => r.UpdateAsync(It.IsAny<PlanMembresia>()), Times.Never);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DeleteAsync_PlanConMembresias_SeRechazaYPideDesactivarlo(bool activo)
    {
        var plan = new PlanMembresia { Id = 3, Nombre = "Plan Trimestral", Activo = activo };
        var mockRepo = new Mock<IMembershipPlanRepository>();
        mockRepo.Setup(r => r.GetByIdAsync(3)).ReturnsAsync(plan);
        mockRepo.Setup(r => r.CountMembershipsAsync(3)).ReturnsAsync(4);
        mockRepo.Setup(r => r.HasOtherActivePlanAsync(3)).ReturnsAsync(true);
        var service = new MembershipPlanService(mockRepo.Object);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => service.DeleteAsync(3));

        Assert.Contains("'Plan Trimestral' porque 4 membresía(s) lo usan", ex.Message);
        Assert.Contains("Desactívelo", ex.Message);
        mockRepo.Verify(r => r.DeleteAsync(It.IsAny<PlanMembresia>()), Times.Never);
    }

    [Fact]
    public async Task ElUnicoPlanActivo_NoSeDesactivaNiSeEliminaPeroSiSeEdita()
    {
        var plan = new PlanMembresia { Id = 1, Nombre = "Plan Básico", PrecioCOP = 50_000m, DuracionDias = 30, Activo = true };
        var mockRepo = new Mock<IMembershipPlanRepository>();
        mockRepo.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(plan);
        mockRepo.Setup(r => r.CountMembershipsAsync(1)).ReturnsAsync(0);
        mockRepo.Setup(r => r.HasOtherActivePlanAsync(1)).ReturnsAsync(false);
        var service = new MembershipPlanService(mockRepo.Object);

        var borrado = await Assert.ThrowsAsync<InvalidOperationException>(() => service.DeleteAsync(1));
        Assert.Contains("No se puede eliminar el plan 'Plan Básico' porque no queda otro plan activo", borrado.Message);
        var desactivado = await Assert.ThrowsAsync<InvalidOperationException>(() => service.SetStatusAsync(1, false));
        Assert.Contains("No se puede desactivar", desactivado.Message);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateAsync(1, PlanValido(activo: false)));
        Assert.True(plan.Activo);
        mockRepo.Verify(r => r.UpdateAsync(It.IsAny<PlanMembresia>()), Times.Never);
        mockRepo.Verify(r => r.DeleteAsync(It.IsAny<PlanMembresia>()), Times.Never);

        // Editar sus datos sin desactivarlo, o volver a activarlo, sí se permite
        var dto = PlanValido();
        dto.PrecioCOP = 55_000m;
        var editado = await service.UpdateAsync(1, dto);
        Assert.Equal(55_000m, editado!.PrecioCOP);
        Assert.True(editado.Activo);
        Assert.True(await service.SetStatusAsync(1, true));
        mockRepo.Verify(r => r.UpdateAsync(plan), Times.Exactly(2));
    }

    [Fact]
    public async Task SinNingunPlanActivo_ElUltimoPlanQueQuedaNoSeElimina()
    {
        var plan = new PlanMembresia { Id = 2, Nombre = "Plan Premium", Activo = false };
        var mockRepo = new Mock<IMembershipPlanRepository>();
        mockRepo.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(plan);
        mockRepo.Setup(r => r.CountMembershipsAsync(2)).ReturnsAsync(0);
        mockRepo.Setup(r => r.HasOtherActivePlanAsync(2)).ReturnsAsync(false);
        var service = new MembershipPlanService(mockRepo.Object);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.DeleteAsync(2));
        mockRepo.Verify(r => r.DeleteAsync(It.IsAny<PlanMembresia>()), Times.Never);

        // Desactivar otra vez un plan inactivo no cambia nada y no se rechaza
        Assert.True(await service.SetStatusAsync(2, false));
        Assert.False(plan.Activo);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task SetStatusAsync_ActivaYDesactivaUnPlanSiQuedaOtroActivo(bool inicial, bool nuevo)
    {
        var plan = new PlanMembresia { Id = 3, Nombre = "Plan Trimestral", PrecioCOP = 140_000m, Activo = inicial };
        var mockRepo = new Mock<IMembershipPlanRepository>();
        mockRepo.Setup(r => r.GetByIdAsync(3)).ReturnsAsync(plan);
        mockRepo.Setup(r => r.HasOtherActivePlanAsync(3)).ReturnsAsync(true);
        var service = new MembershipPlanService(mockRepo.Object);

        Assert.True(await service.SetStatusAsync(3, nuevo));

        Assert.Equal(nuevo, plan.Activo);
        Assert.Equal(140_000m, plan.PrecioCOP);
        mockRepo.Verify(r => r.UpdateAsync(plan), Times.Once);
    }

    [Fact]
    public async Task ElAdministradorVeTodosLosPlanesConUso_RolesNoAdminSoloVenActivosSinUso()
    {
        var mockRepo = new Mock<IMembershipPlanRepository>();
        mockRepo.Setup(r => r.GetAllAsync()).ReturnsAsync(
        [
            new PlanMembresia { Id = 1, Nombre = "Plan Básico", Activo = true },
            new PlanMembresia { Id = 2, Nombre = "Plan Premium", Activo = true },
            new PlanMembresia { Id = 3, Nombre = "Plan Retirado", Activo = false }
        ]);
        mockRepo.Setup(r => r.CountMembershipsByPlanAsync()).ReturnsAsync(new Dictionary<int, int> { [2] = 7, [3] = 2 });
        var service = new MembershipPlanService(mockRepo.Object);

        var conUso = (await service.GetAllWithUsageAsync()).ToList();
        Assert.Equal(3, conUso.Count);
        Assert.Equal(new int?[] { 0, 7, 2 }, conUso.Select(p => p.MembresiasVinculadas));

        var activos = (await service.GetAllAsync()).ToList();
        Assert.Equal(2, activos.Count);
        Assert.All(activos, p =>
        {
            Assert.True(p.Activo);
            Assert.Null(p.MembresiasVinculadas);
        });
    }

    [Fact]
    public async Task UpdateAsync_AlCambiarPrecioODuracion_CongelaCondicionesPreviasEnMembresiasHeredadas()
    {
        var plan = new PlanMembresia { Id = 2, Nombre = "Mensual", PrecioCOP = 120_000m, DuracionDias = 30, Activo = true };
        var mockRepo = new Mock<IMembershipPlanRepository>();
        mockRepo.Setup(r => r.GetByIdAsync(2)).ReturnsAsync(plan);
        var service = new MembershipPlanService(mockRepo.Object);

        var updated = await service.UpdateAsync(2, new SaveMembershipPlanDto
        {
            Nombre = "Mensual 2027",
            Descripcion = "Nuevo valor",
            PrecioCOP = 150_000m,
            DuracionDias = 45,
            Activo = true
        });

        Assert.NotNull(updated);
        Assert.Equal(150_000m, updated!.PrecioCOP);
        Assert.Equal(45, updated.DuracionDias);
        mockRepo.Verify(r => r.SnapshotLegacyMembershipsAsync(2, 120_000m, 30), Times.Once);
        mockRepo.Verify(r => r.UpdateAsync(plan), Times.Once);
    }

    [Fact]
    public void LaListaPublica_NoEnviaElConteoDeMembresias()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(new MembershipPlanDto { Id = 1, Nombre = "Plan Básico" });
        Assert.DoesNotContain("MembresiasVinculadas", json);

        var admin = System.Text.Json.JsonSerializer.Serialize(new MembershipPlanDto { Id = 1, MembresiasVinculadas = 0 });
        Assert.Contains("\"MembresiasVinculadas\":0", admin);
    }
}
