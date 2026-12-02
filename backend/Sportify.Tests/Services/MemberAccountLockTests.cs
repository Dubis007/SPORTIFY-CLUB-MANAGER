using Microsoft.EntityFrameworkCore;
using Moq;
using Sportify.Application.DTOs.Evaluations;
using Sportify.Application.DTOs.MedicalRecords;
using Sportify.Application.DTOs.MembershipPlans;
using Sportify.Application.DTOs.Memberships;
using Sportify.Application.DTOs.Payments;
using Sportify.Application.DTOs.Registrations;
using Sportify.Application.DTOs.Users;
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
        public Task<T> ForAccountsAsync<T>(Func<Task<T>> operation) => RunAsync("cuentas", operation);
        public Task<T> ForPlanCatalogAsync<T>(Func<Task<T>> operation) => RunAsync("planes", operation);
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
        Estado = EstadoPago.PENDIENTE,
        Comprobante = new ComprobantePago
        {
            PagoId = 10,
            RutaArchivo = "receipts/pago-10.pdf",
            NombreArchivo = "pago-10.pdf",
            TipoMime = "application/pdf",
            TamanoBytes = 1024
        }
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

    [Fact]
    public async Task AsistenciaConvocatoriasYEvaluaciones_BloqueanLaCuentaDelDeportista()
    {
        var trainings = new Mock<ITrainingRepository>();
        trainings.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(new Entrenamiento { Id = 1, Estado = "PENDIENTE" });
        trainings.Setup(r => r.IsActiveMemberAsync(UsuarioId)).ReturnsAsync(true);
        var registrations = new Mock<IRegistrationRepository>();
        registrations.Setup(r => r.CompetitionExistsAsync(9)).ReturnsAsync(true);
        registrations.Setup(r => r.IsActiveMemberAsync(UsuarioId)).ReturnsAsync(true);
        registrations.Setup(r => r.GetByIdAsync(7)).ReturnsAsync(
            new InscripcionCompetencia { Id = 7, UsuarioId = UsuarioId, Estado = EstadoInscripcion.PENDIENTE });
        var evaluations = new Mock<IEvaluationRepository>();
        evaluations.Setup(r => r.GetInscripcionAsync(7)).ReturnsAsync(
            new InscripcionCompetencia { Id = 7, UsuarioId = UsuarioId, Estado = EstadoInscripcion.CONFIRMADA });

        var (marcada, _) = await new TrainingService(trainings.Object, accountLock: _lock)
            .MarkAttendanceAsync(1, UsuarioId, EstadoAsistencia.PRESENTE, null);
        var inscripciones = new RegistrationService(registrations.Object, _lock);
        var convocada = await inscripciones.CreateAsync(new SaveRegistrationDto { UsuarioId = UsuarioId, CompetenciaId = 9 });
        await inscripciones.RespondToInvitationAsync(registrationId: 7, userId: UsuarioId, accept: false);
        var (evaluada, _, _) = await new EvaluationService(evaluations.Object, _lock)
            .CreateAsync(new SaveEvaluationDto { InscripcionId = 7, Puntaje = 9m, ObservacionPropia = "Muy bien" }, currentUserId: 3);

        Assert.True(marcada && evaluada);
        Assert.NotNull(convocada);
        Assert.Equal(Enumerable.Repeat(new[] { "bloquea titular 4", "libera titular 4" }, 4).SelectMany(e => e), _lock.Eventos);
    }

    [Fact]
    public async Task RespondToInvitationAsync_YaRespondioEnOtraPestana_NoLaCambia()
    {
        var invitacion = new InscripcionCompetencia { Id = 7, UsuarioId = UsuarioId, Estado = EstadoInscripcion.PENDIENTE };
        var registrations = new Mock<IRegistrationRepository>();
        registrations.Setup(r => r.GetByIdAsync(7)).ReturnsAsync(invitacion);
        _lock.AlObtenerlo = () => invitacion.Estado = EstadoInscripcion.CONFIRMADA;

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new RegistrationService(registrations.Object, _lock).RespondToInvitationAsync(7, UsuarioId, accept: false));

        Assert.Equal(EstadoInscripcion.CONFIRMADA, invitacion.Estado);
    }

    [Fact]
    public async Task AltasYCambiosDeCuentas_PasanDeAUnoYLosArchivosSeBorranDespuesDeConfirmar()
    {
        var files = new Mock<IFileStorageService>();
        files.Setup(f => f.DeleteFile(It.IsAny<string>()))
            .Callback((string ruta) => _lock.Eventos.Add($"borra {ruta}"));
        var users = new Mock<IUserRepository>();
        users.Setup(r => r.GetByIdAsync(UsuarioId)).ReturnsAsync(() => new Usuario
        {
            Id = UsuarioId, Nombre = "Mario", Apellido = "Miembro", Correo = "mario@sportify.com", NumeroDocumento = "1010200300"
        });
        users.Setup(r => r.DeleteAsync(UsuarioId)).ReturnsAsync(["carnet-photos/a.png"]);
        var perfiles = new Mock<IMemberProfileRepository>();
        perfiles.Setup(r => r.GetUserByIdAsync(UsuarioId)).ReturnsAsync(new Usuario { Id = UsuarioId, NumeroDocumento = "1010200300" });
        var fichas = new Mock<IMedicalRecordRepository>();
        fichas.Setup(r => r.UpsertAsync(It.IsAny<FichaMedica>())).ReturnsAsync((FichaMedica f) => f);
        var cuentas = new UserService(users.Object, files.Object, _lock);

        await cuentas.CreateAsync(new CreateUserDto
        {
            Nombre = "Ana", Apellido = "Ríos", Correo = "ana@sportify.com", Contrasena = "Club2026!",
            TipoDocumento = "CC", NumeroDocumento = "1010200301", RolNombre = "MIEMBRO"
        });
        await cuentas.UpdateAsync(UsuarioId, new UpdateUserDto { Nombre = "Mario", Apellido = "Miembro", Correo = "mario@sportify.com" });
        await cuentas.SetStatusAsync(UsuarioId, activo: false);
        await cuentas.DeleteAsync(UsuarioId);
        await new MemberProfileService(perfiles.Object, users.Object, _lock).UpdateDocumentAsync(UsuarioId, "CC", "1010200302");
        await new MedicalRecordService(fichas.Object, users.Object, _lock).UpsertAsync(
            UsuarioId,
            new SaveMedicalRecordDto
            {
                Apellidos = "Miembro", Identificacion = "1010200300", TipoSangre = "O+", Eps = "Sura",
                Acudientes = [new GuardianDto { Nombres = "Luz", Apellidos = "Díaz", Telefono = "3001234567", Identificacion = "52100200", TipoSangre = "A+" }]
            },
            UsuarioId,
            "MIEMBRO");

        string[] turno = ["bloquea cuentas", "libera cuentas"];
        Assert.Equal([.. turno, .. turno, .. turno, .. turno, "borra carnet-photos/a.png", .. turno, .. turno], _lock.Eventos);
    }

    [Fact]
    public async Task CambiosDelCatalogoDePlanes_PasanDeAUnoYElUltimoActivoSeCompruebaConElTurno()
    {
        var plan = new PlanMembresia { Id = 1, Nombre = "Plan Básico", PrecioCOP = 50_000m, DuracionDias = 30, Activo = true };
        var otroActivo = true;
        var planes = new Mock<IMembershipPlanRepository>();
        planes.Setup(r => r.GetByIdAsync(1)).ReturnsAsync(plan);
        planes.Setup(r => r.HasOtherActivePlanAsync(1)).ReturnsAsync(() => otroActivo);
        var service = new MembershipPlanService(planes.Object, _lock);

        // Mientras esta petición esperaba el turno, otra desactivó el otro plan activo
        _lock.AlObtenerlo = () => otroActivo = false;

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SetStatusAsync(1, activo: false));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.DeleteAsync(1));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.UpdateAsync(
            1, new SaveMembershipPlanDto { Nombre = "Plan Básico", PrecioCOP = 50_000m, DuracionDias = 30, Activo = false }));

        Assert.True(plan.Activo);
        planes.Verify(r => r.UpdateAsync(It.IsAny<PlanMembresia>()), Times.Never);
        planes.Verify(r => r.DeleteAsync(It.IsAny<PlanMembresia>()), Times.Never);
        Assert.Equal(["bloquea planes", "bloquea planes", "bloquea planes"], _lock.Eventos);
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
