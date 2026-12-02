using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Moq;
using Sportify.Application.DTOs.Audit;
using Sportify.Application.Interfaces;
using Sportify.Application.Services;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Infrastructure.Storage;

namespace Sportify.Tests.Services;

/// <summary>Archivos que quedaban en el disco tras borrar o reemplazar su registro, y borrado de usuarios con historial.</summary>
public sealed class StoredFileCleanupTests : IDisposable
{
    private readonly string _storageRoot;
    private readonly FileStorageService _storage;

    public StoredFileCleanupTests()
    {
        _storageRoot = Path.Combine(Path.GetTempPath(), "sportify-cleanup-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(_storageRoot, "receipts"));
        Directory.CreateDirectory(Path.Combine(_storageRoot, "carnet-photos"));

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["StorageSettings:ComprobantesPath"] = _storageRoot })
            .Build();
        _storage = new FileStorageService(configuration);
    }

    public void Dispose()
    {
        if (Directory.Exists(_storageRoot))
            Directory.Delete(_storageRoot, recursive: true);
    }

    private string GivenFile(string relativePath)
    {
        var fullPath = Path.Combine(_storageRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        File.WriteAllText(fullPath, "%PDF-1.4 prueba");
        return fullPath;
    }

    [Fact]
    public void DeleteStoredFiles_BorraLosArchivosIncluidoElDeUnRegistroAntiguoSinCarpeta()
    {
        var comprobante = GivenFile("receipts/a1.pdf");
        var antiguo = GivenFile("receipts/b2.pdf");
        var foto = GivenFile("carnet-photos/c3.png");

        var (borrados, fallidos) = StoredFileCleanup.DeleteStoredFiles(
            _storage, ["receipts/a1.pdf", "b2.pdf", "carnet-photos/c3.png", "receipts/no-existe.pdf", null, "  "]);

        Assert.Equal(3, borrados);
        Assert.Equal(0, fallidos);
        Assert.False(File.Exists(comprobante));
        Assert.False(File.Exists(antiguo));
        Assert.False(File.Exists(foto));
    }

    [Fact]
    public void DeleteStoredFiles_RutaQueEscapaDeLaCarpeta_NoBorraNadaYSeCuentaComoFallida()
    {
        var fuera = Path.Combine(Path.GetDirectoryName(_storageRoot)!, $"fuera-{Guid.NewGuid():N}.txt");
        File.WriteAllText(fuera, "no tocar");
        try
        {
            var (borrados, fallidos) = StoredFileCleanup.DeleteStoredFiles(_storage, [$"../{Path.GetFileName(fuera)}"]);

            Assert.Equal(0, borrados);
            Assert.Equal(1, fallidos);
            Assert.True(File.Exists(fuera));
        }
        finally
        {
            File.Delete(fuera);
        }
    }

    [Fact]
    public async Task HardDeleteByAdminAsync_BorraDelDiscoLosComprobantesDeLosPagosEliminados()
    {
        // Caso de la prueba: tras el borrado físico de la membresía el PDF seguía en receipts/
        var comprobante = GivenFile("receipts/pago-1.pdf");
        var hoy = Sportify.Domain.Time.ColombiaClock.Today;
        var membresia = new Membresia
        {
            Id = 10,
            UsuarioId = 4,
            PlanMembresiaId = 2,
            Estado = EstadoMembresia.ACTIVA,
            FechaInicio = hoy.AddDays(-5),
            FechaFin = hoy.AddDays(25),
            PlanMembresia = new PlanMembresia { Id = 2, Nombre = "Plan Mensual", PrecioCOP = 100_000m, DuracionDias = 30 }
        };
        var repo = new Mock<IMembershipRepository>();
        repo.Setup(r => r.GetByIdWithDetailsAsync(10)).ReturnsAsync(membresia);
        repo.Setup(r => r.HardDeleteAsync(membresia)).ReturnsAsync(["receipts/pago-1.pdf"]);
        var audit = new Mock<IAuditLogService>();

        var deleted = await new MembershipService(repo.Object, audit.Object, _storage)
            .HardDeleteByAdminAsync(10, adminUserId: 1, adminEmail: "admin@sportify.com");

        Assert.True(deleted);
        Assert.False(File.Exists(comprobante));
        audit.Verify(a => a.RecordAsync(It.Is<CreateAuditLogDto>(l => l.Detalle!.Contains("Comprobantes borrados del disco: 1"))), Times.Once);
    }

    [Fact]
    public async Task DeleteAsync_DeportistaSinHistorialComoPersonal_BorraSuFotoYSusComprobantes()
    {
        var foto = GivenFile("carnet-photos/foto-4.png");
        var comprobante = GivenFile("receipts/pago-4.pdf");
        var repo = new Mock<IUserRepository>();
        repo.Setup(r => r.GetByIdAsync(4)).ReturnsAsync(new Usuario { Id = 4 });
        repo.Setup(r => r.DeleteAsync(4)).ReturnsAsync(["carnet-photos/foto-4.png", "receipts/pago-4.pdf"]);

        await new UserService(repo.Object, _storage).DeleteAsync(4);

        repo.Verify(r => r.DeleteAsync(4), Times.Once);
        Assert.False(File.Exists(foto));
        Assert.False(File.Exists(comprobante));
    }

    [Fact]
    public async Task DeleteAsync_PersonalConEntrenamientosOPagosAprobados_SeRechazaConMensajeEnLugarDeUn500()
    {
        // Caso de la prueba: borrar al ENTRENADOR que dirige un entrenamiento respondió 500
        var repo = new Mock<IUserRepository>();
        repo.Setup(r => r.GetByIdAsync(3)).ReturnsAsync(new Usuario { Id = 3 });
        repo.Setup(r => r.CountStaffHistoryAsync(3)).ReturnsAsync((2, 1, 0));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => new UserService(repo.Object, _storage).DeleteAsync(3));

        Assert.Contains("1 entrenamiento(s) que dirige", ex.Message);
        Assert.Contains("2 pago(s) aprobados", ex.Message);
        Assert.Contains("Desactívelo", ex.Message);
        repo.Verify(r => r.DeleteAsync(It.IsAny<int>()), Times.Never);
    }

    [Fact]
    public async Task UploadCarnetPhotoAsync_ReemplazarLaFoto_BorraLaAnteriorDelDisco()
    {
        var anterior = GivenFile("carnet-photos/anterior.png");
        byte[] bytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, .. Encoding.ASCII.GetBytes("png")];
        IFormFile file = new FormFile(new MemoryStream(bytes), 0, bytes.Length, "archivo", "nueva.png")
        {
            Headers = new HeaderDictionary(),
            ContentType = "image/png"
        };
        var user = new Usuario { Id = 4, Nombre = "Mario", Apellido = "Miembro", Activo = true, FotoCarnetRuta = "carnet-photos/anterior.png" };
        var repo = new Mock<IUserRepository>();
        repo.Setup(r => r.GetByIdAsync(4)).ReturnsAsync(user);

        var dto = await new VirtualCarnetService(repo.Object, _storage, new Mock<IPaymentRepository>().Object)
            .UploadCarnetPhotoAsync(4, file, requesterUserId: 4, requesterRole: "MIEMBRO");

        Assert.True(dto.TieneFoto);
        Assert.False(File.Exists(anterior));
        Assert.StartsWith("carnet-photos/", user.FotoCarnetRuta);
        Assert.True(File.Exists(Path.Combine(_storageRoot, user.FotoCarnetRuta!.Replace('/', Path.DirectorySeparatorChar))));
    }
}
