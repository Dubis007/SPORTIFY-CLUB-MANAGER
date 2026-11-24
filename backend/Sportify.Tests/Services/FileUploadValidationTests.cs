using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Sportify.Api.Controllers;
using Sportify.Application.Interfaces;
using Sportify.Application.Security;

namespace Sportify.Tests.Services;

public class FileUploadValidationTests
{
    private static readonly byte[] JpegHeader = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46];
    private static readonly byte[] PngHeader = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D];
    private static readonly byte[] PdfHeader = "%PDF-1.4\n%âãÏÓ\n"u8.ToArray();

    /// <summary>Archivo simulado: el tamaño se declara aparte y el contenido es solo la cabecera.</summary>
    private static IFormFile CreateMockFormFile(string fileName, long lengthBytes, string contentType = "image/jpeg", byte[]? content = null)
    {
        content ??= Path.GetExtension(fileName).ToLowerInvariant() switch
        {
            ".png" => PngHeader,
            ".pdf" => PdfHeader,
            _ => JpegHeader
        };

        var fileMock = new Mock<IFormFile>();
        fileMock.Setup(f => f.FileName).Returns(fileName);
        fileMock.Setup(f => f.Length).Returns(lengthBytes);
        fileMock.Setup(f => f.ContentType).Returns(contentType);
        fileMock.Setup(f => f.OpenReadStream()).Returns(() => new MemoryStream(content));
        return fileMock.Object;
    }

    [Theory]
    [InlineData("comprobante.png", "image/png")]
    [InlineData("comprobante.jpg", "image/jpeg")]
    [InlineData("comprobante.jpeg", "image/jpeg")]
    [InlineData("comprobante.pdf", "application/pdf")]
    public void Validate_FirmaQueCoincideConLaExtension_RetornaTrue(string fileName, string contentType)
    {
        var (isValid, error) = FileUploadValidator.Validate(CreateMockFormFile(fileName, 2048, contentType));

        Assert.True(isValid, error);
    }

    [Fact]
    public void Validate_PdfConLaCabeceraDentroDelPrimerKilobyte_RetornaTrue()
    {
        var content = new byte[600];
        "%PDF-1.7"u8.CopyTo(content.AsSpan(200));

        var (isValid, error) = FileUploadValidator.Validate(
            CreateMockFormFile("extracto.pdf", content.Length, "application/pdf", content));

        Assert.True(isValid, error);
    }

    [Theory]
    [InlineData("foto.png", "image/png")]
    [InlineData("foto.jpg", "image/jpeg")]
    [InlineData("comprobante.pdf", "application/pdf")]
    public void Validate_HtmlDisfrazadoDeImagenOPdf_RetornaFalse(string fileName, string contentType)
    {
        // Caso de la prueba: un HTML con extensión .png y MIME image/png se guardó como foto del carnet
        var html = "<!doctype html><html><body><script>alert(document.domain)</script></body></html>"u8.ToArray();

        var (isValid, error) = FileUploadValidator.Validate(CreateMockFormFile(fileName, html.Length, contentType, html));

        Assert.False(isValid);
        Assert.Contains("contenido", error);
    }

    [Theory]
    [InlineData("foto.png", "image/png", "jpeg")]
    [InlineData("foto.jpg", "image/jpeg", "png")]
    public void Validate_FirmaDeOtroFormato_RetornaFalse(string fileName, string contentType, string realFormat)
    {
        var content = realFormat == "png" ? PngHeader : JpegHeader;

        var (isValid, _) = FileUploadValidator.Validate(CreateMockFormFile(fileName, content.Length, contentType, content));

        Assert.False(isValid);
    }

    [Fact]
    public void Validate_ArchivoQueNoSePuedeLeer_RetornaFalse()
    {
        var fileMock = new Mock<IFormFile>();
        fileMock.Setup(f => f.FileName).Returns("foto.png");
        fileMock.Setup(f => f.Length).Returns(1024);
        fileMock.Setup(f => f.ContentType).Returns("image/png");
        fileMock.Setup(f => f.OpenReadStream()).Throws(new IOException("Conexión cerrada"));

        var (isValid, _) = FileUploadValidator.Validate(fileMock.Object);

        Assert.False(isValid);
    }

    [Theory]
    [InlineData(512 * 1024)]
    [InlineData(3 * 1024 * 1024)]
    [InlineData(5 * 1024 * 1024)]
    public void Validate_ArchivoJpgValidoDeHasta5MB_RetornaTrue(long lengthBytes)
    {
        var file = CreateMockFormFile("comprobante_pago.jpg", lengthBytes, "image/jpeg");

        var (isValid, error) = FileUploadValidator.Validate(file);

        Assert.True(isValid);
        Assert.Equal(string.Empty, error);
    }

    [Fact]
    public void Validate_ArchivoMayorA5MB_RetornaFalseYMensajeDeLimite()
    {
        var file = CreateMockFormFile("comprobante_pesado.jpg", (5 * 1024 * 1024) + 1024, "image/jpeg");

        var (isValid, error) = FileUploadValidator.Validate(file);

        Assert.False(isValid);
        Assert.Contains("5 MB", error);
    }

    [Fact]
    public void LimiteDePeticion_DejaMargenSobreElArchivoParaResponder400Legible()
    {
        Assert.Equal(5 * 1024 * 1024, FileUploadValidator.DefaultMaxFileSizeBytes);
        Assert.True(FileUploadValidator.MaxRequestBodyBytes > FileUploadValidator.DefaultMaxFileSizeBytes);
    }

    [Theory]
    [InlineData("malware.exe", "application/x-msdownload")]
    [InlineData("script.php.jpg", "image/jpeg")]
    [InlineData("../../etc/passwd.jpg", "image/jpeg")]
    [InlineData("vector.svg", "image/svg+xml")]
    public void Validate_ExtensionesPeligrosasODobleExtension_RetornaFalse(string fileName, string contentType)
    {
        var file = CreateMockFormFile(fileName, 1024, contentType);

        var (isValid, _) = FileUploadValidator.Validate(file);

        Assert.False(isValid);
    }

    [Fact]
    public async Task ReceiptsController_Upload_ArchivoExcede5MB_RechazaCon400AntesDeGuardar()
    {
        var receiptServiceMock = new Mock<IReceiptService>();
        var controller = new ReceiptsController(receiptServiceMock.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                    {
                        new Claim(ClaimTypes.NameIdentifier, "4"),
                        new Claim(ClaimTypes.Role, "MIEMBRO")
                    }, "TestAuth"))
                }
            }
        };

        var oversizedFile = CreateMockFormFile("soporte.jpg", 6 * 1024 * 1024, "image/jpeg");

        var result = await controller.Upload(pagoId: 1, archivo: oversizedFile);

        Assert.IsType<BadRequestObjectResult>(result);
        receiptServiceMock.Verify(
            s => s.SaveReceiptAsync(It.IsAny<int>(), It.IsAny<IFormFile>(), It.IsAny<int?>()),
            Times.Never);
    }
}
