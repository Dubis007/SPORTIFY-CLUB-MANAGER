using Microsoft.EntityFrameworkCore;
using Moq;
using Sportify.Application.DTOs.Memberships;
using Sportify.Application.DTOs.Payments;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Domain.Time;
using Sportify.Infrastructure.Persistence;

namespace Sportify.Tests.Services;

/// <summary>
/// Las operaciones que mueven dinero corren con la cuenta del titular bloqueada y leen los datos dentro del bloqueo.
/// El bloqueo real (SELECT … FOR UPDATE) se prueba contra la base de datos con aprobaciones simultáneas.
/// </summary>
public class MemberAccountLockTests
{
    private const int UsuarioId = 4;
    private const int MembresiaId = 3;

    /// <summary>Anota qué se bloqueó. <see cref="AlObtenerlo"/> simula lo que otra petición confirmó mientras esta esperaba.</summary>
    private sealed class RecordingLock : IMemberAccountLock
    {
        public List<string> Eventos { get; } = [];
        public Action? AlObtenerlo { get; set; }

        public Task<T> ForMemberAsync<T>(int usuarioId, Func<Task<T>> operation) => RunAsync($"titular {usuarioId}", operation);
        public Task<T> ForMembershipAsync<T>(int membresiaId, Func<Task<T>> operation) => RunAsync($"membresía {membresiaId}", operation);
        public Task<T> ForPaymentAsync<T>(int pagoId, Func<Task<T>> operation) => RunAsync($"pago {pagoId}", operation);

        private async Task<T> RunAsync<T>(string clave, Func<Task<T>> operation)
        {
            Eventos.Add($"bloquea {clave}");
            AlObtenerlo?.Invoke();
            var result = await operation();
            Eventos.Add($"libera {clave}");
            return result;
        }
    }

    private readonly RecordingLock _lock = new();
    private readonly Mock<IPaymentRepository> _payments = new();
    private readonly Mock<IMembershipRepository> _memberships = new();

    private PaymentService PaymentService => new(_payments.Object, new Mock<IFileStorageService>().Object, _lock);

    private static Membresia BuildMembership(EstadoMembresia estado = EstadoMembresia.ACTIVA) => new()
    {
        Id = MembresiaId,
        UsuarioId = UsuarioId,
        Estado = estado,
        FechaInicio = ColombiaClock.Today.AddDays(-20),
        FechaFin = ColombiaClock.Today.AddDays(10),
        Usuario = new Usuario { Id = UsuarioId, Nombre = "Mario", Apellido = "Miembro" },
        PlanMembresia = new PlanMembresia { Id = 2, Nombre = "Plan Premium", PrecioCOP = 120_000m, DuracionDias = 30 }
    };

    private static Pago BuildPendingPayment(Membresia membresia) => new()
    {
        Id = 10,
        UsuarioId = UsuarioId,
        MembresiaId = membresia.Id,
        Membresia = membresia,
        TipoPago = TipoPago.MENSUALIDAD_TOTAL,
        MontoCOP = 120_000m,
        Estado = EstadoPago.PENDIENTE
    };

    [Fact]
    public async Task ApproveAsync_OtraPeticionLoAproboMientrasEsperaba_NoLoAplicaDosVeces()
    {
        var membresia = BuildMembership();
        var finAntes = membresia.FechaFin;
        var pago = BuildPendingPayment(membresia);
        _payments.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(pago);
        _lock.AlObtenerlo = () => pago.Estado = EstadoPago.APROBADO;

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => PaymentService.ApproveAsync(10, aprobadorId: 2));

        Assert.Contains("PENDIENTE", ex.Message);
        Assert.Equal(finAntes, membresia.FechaFin);
        _payments.Verify(r => r.UpdateAsync(It.IsAny<Pago>()), Times.Never);
    }

    [Fact]
    public async Task RejectAsync_OtraPeticionLoAproboMientrasEsperaba_NoLoRechaza()
    {
        var pago = BuildPendingPayment(BuildMembership());
        _payments.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(pago);
        _lock.AlObtenerlo = () => pago.Estado = EstadoPago.APROBADO;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            PaymentService.RejectAsync(10, aprobadorId: 2, new RejectPaymentDto { ComentarioRechazo = "Comprobante ilegible" }));

        Assert.Equal(EstadoPago.APROBADO, pago.Estado);
        _payments.Verify(r => r.UpdateAsync(It.IsAny<Pago>()), Times.Never);
    }

    [Fact]
    public async Task OperacionesDePagos_BloqueanLaCuentaDelTitular()
    {
        var membresia = BuildMembership();
        var pago = BuildPendingPayment(membresia);
        var usuario = new Usuario { Id = UsuarioId, Nombre = "Mario", Apellido = "Miembro" };
        _payments.Setup(r => r.UserExistsAsync(UsuarioId)).ReturnsAsync(true);
        _payments.Setup(r => r.GetByIdAsync(10)).ReturnsAsync(pago);
        _payments.Setup(r => r.GetMembresiaByIdAsync(MembresiaId)).ReturnsAsync(membresia);
        _payments.Setup(r => r.CreateAsync(It.IsAny<Pago>())).ReturnsAsync((Pago p) => p);
        _payments.Setup(r => r.GetUserWithFinancialHistoryAsync(UsuarioId)).ReturnsAsync(usuario);
        _payments.Setup(r => r.GetLiquidacionesByUserAsync(UsuarioId)).ReturnsAsync([]);

        await PaymentService.ApproveAsync(10, aprobadorId: 2);
        await PaymentService.ManualRegisterAsync(aprobadorId: 2, new ManualPaymentDto
        {
            UsuarioId = UsuarioId,
            MembresiaId = MembresiaId,
            TipoPago = TipoPago.MENSUALIDAD_TOTAL,
            MontoCOP = 120_000m
        });
        await PaymentService.SetOverdueTrainingAuthorizationAsync(UsuarioId, autorizado: true);

        Assert.Equal(
            ["bloquea pago 10", "libera pago 10", "bloquea titular 4", "libera titular 4", "bloquea titular 4", "libera titular 4"],
            _lock.Eventos);
    }

    [Fact]
    public async Task OperacionesDeMembresias_BloqueanLaCuentaYBorranLosArchivosDespuesDeConfirmar()
    {
        var files = new Mock<IFileStorageService>();
        files.Setup(f => f.DeleteFile(It.IsAny<string>()))
            .Callback((string ruta) => _lock.Eventos.Add($"borra {ruta}"));
        var service = new MembershipService(_memberships.Object, fileStorageService: files.Object, accountLock: _lock);
        _memberships.Setup(r => r.IsActiveMemberAsync(UsuarioId)).ReturnsAsync(true);
        _memberships.Setup(r => r.GetPlanByIdAsync(2)).ReturnsAsync(BuildMembership().PlanMembresia);
        _memberships.Setup(r => r.AddAsync(It.IsAny<Membresia>())).ReturnsAsync((Membresia m) => m);
        _memberships.Setup(r => r.GetByIdWithDetailsAsync(MembresiaId)).ReturnsAsync(() => BuildMembership());
        _memberships.Setup(r => r.HardDeleteAsync(It.IsAny<Membresia>())).ReturnsAsync(["receipts/a.pdf"]);

        await service.CreateMembershipAsync(new CreateMembershipDto { UsuarioId = UsuarioId, PlanMembresiaId = 2, FechaInicio = ColombiaClock.Today });
        await service.UpdateMembershipStatusAsync(MembresiaId, new UpdateMembershipStatusDto { Estado = EstadoMembresia.VENCIDA });
        await service.CancelOwnMembershipAsync(MembresiaId, UsuarioId);
        Assert.True(await service.HardDeleteByAdminAsync(MembresiaId, adminUserId: 1, adminEmail: "admin@sportify.com"));

        Assert.Equal(
            [
                "bloquea titular 4", "libera titular 4",
                "bloquea membresía 3", "libera membresía 3",
                "bloquea membresía 3", "libera membresía 3",
                "bloquea membresía 3", "libera membresía 3", "borra receipts/a.pdf"
            ],
            _lock.Eventos);
    }

    private static SportifyDbContext CreateContext() => new(
        new DbContextOptionsBuilder<SportifyDbContext>()
            .UseMySQL("Server=localhost;Database=sportify_lock_test;Uid=root;Pwd=;")
            .Options);

    [Fact]
    public void TrackForUpdate_AprobarUnPago_SoloEscribeLoQueCambio()
    {
        // Antes se escribían también el titular, el plan y el aprobador con los valores leídos al comienzo de la petición
        using var context = CreateContext();
        var membresia = BuildMembership();
        var pago = BuildPendingPayment(membresia);
        pago.AprobadoPor = new Usuario { Id = 2, Nombre = "Carlos", Apellido = "Contador" };
        pago.AprobadoPorId = 2;
        context.Attach(pago);

        pago.Estado = EstadoPago.APROBADO;
        membresia.FechaFin = membresia.FechaFin.AddDays(30);
        context.TrackForUpdate(pago);
        context.ChangeTracker.DetectChanges();

        Assert.Equal([nameof(Pago.Estado)], ModifiedProperties(context, pago));
        Assert.Equal([nameof(Membresia.FechaFin)], ModifiedProperties(context, membresia));
        Assert.Equal(EntityState.Unchanged, context.Entry(membresia.Usuario).State);
        Assert.Equal(EntityState.Unchanged, context.Entry(membresia.PlanMembresia).State);
        Assert.Equal(EntityState.Unchanged, context.Entry(pago.AprobadoPor).State);
    }

    [Fact]
    public void TrackForUpdate_EditarUnPerfil_NoReescribeLasMembresiasNiLosPagosDelTitular()
    {
        using var context = CreateContext();
        var membresia = BuildMembership();
        var usuario = membresia.Usuario;
        usuario.Membresias.Add(membresia);
        usuario.Pagos.Add(BuildPendingPayment(membresia));
        context.Attach(usuario);

        usuario.Nombre = "Mario Andrés";
        context.TrackForUpdate(usuario);
        context.ChangeTracker.DetectChanges();

        Assert.Equal([nameof(Usuario.Nombre)], ModifiedProperties(context, usuario));
        Assert.Equal(EntityState.Unchanged, context.Entry(membresia).State);
        Assert.Equal(EntityState.Unchanged, context.Entry(usuario.Pagos.Single()).State);
    }

    private static string[] ModifiedProperties(DbContext context, object entity) =>
        context.Entry(entity).Properties.Where(p => p.IsModified).Select(p => p.Metadata.Name).ToArray();
}
