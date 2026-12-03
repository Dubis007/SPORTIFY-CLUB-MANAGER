using Microsoft.AspNetCore.Http;
using Sportify.Application.DTOs.Carnet;
using Sportify.Application.Interfaces;
using Sportify.Application.Security;
using Sportify.Domain.Entities;
using Sportify.Domain.Rules;
using Sportify.Domain.Time;

namespace Sportify.Application.Services;

public class VirtualCarnetService : IVirtualCarnetService
{
    private static readonly string[] AllowedPhotoExtensions = [".jpg", ".jpeg", ".png"];

    private readonly IUserRepository _userRepository;
    private readonly IFileStorageService _fileStorageService;
    private readonly IPaymentRepository _paymentRepository;

    public VirtualCarnetService(
        IUserRepository userRepository,
        IFileStorageService fileStorageService,
        IPaymentRepository paymentRepository)
    {
        _userRepository = userRepository;
        _fileStorageService = fileStorageService;
        _paymentRepository = paymentRepository;
    }

    /// <summary>
    /// Se paga mes vencido: el carnet del deportista está activo mientras no tenga cuotas que pasaron su fecha límite, o
    /// con autorización para entrenar en mora. Las liquidaciones se necesitan porque un mes de $0 no es una cuota.
    /// </summary>
    public static (string EstadoCarnet, string Motivo) EvaluateCarnetStatus(
        Usuario u,
        string primaryRole,
        DateTime todayColombia,
        IEnumerable<LiquidacionMensual> liquidaciones)
    {
        if (u.Club is not null && !u.Club.EstaOperativo)
        {
            var detalleClub = string.IsNullOrWhiteSpace(u.Club.MotivoSuspension)
                ? $"Club '{u.Club.Nombre}' suspendido temporalmente"
                : $"Club '{u.Club.Nombre}' suspendido temporalmente ({u.Club.MotivoSuspension.Trim()})";
            return ("CLUB_SUSPENDIDO", detalleClub);
        }

        if (!u.Activo)
            return ("INACTIVO", "Cuenta de usuario inactiva");

        if (!string.Equals(primaryRole, "MIEMBRO", StringComparison.OrdinalIgnoreCase))
            return ("ACTIVO", $"Personal institucional activo ({primaryRole})");

        var membresias = u.Membresias ?? [];
        if (membresias.Any(m => MembershipDebtRules.IsInGoodStanding(m, membresias, liquidaciones, todayColombia)))
            return ("ACTIVO", "Membresía activa y al día");

        // Regla confirmada: Si el miembro está en mora pero tiene autorización para entrenar, el QR sale ACTIVO
        if (u.AutorizadoEntrenarEnMora)
            return ("ACTIVO", "Activo con autorización especial de entrenamiento");

        return ("INACTIVO", "Membresía vencida o inactiva");
    }

    public async Task<VirtualCarnetDto?> GetCarnetByUserIdAsync(
        int targetUserId,
        int requesterUserId,
        string requesterRole)
    {
        var role = (requesterRole ?? string.Empty).Trim().ToUpperInvariant();
        if (role != "ADMIN" && role != "SUPERADMIN" && requesterUserId != targetUserId)
        {
            throw new UnauthorizedAccessException("Solo el titular o el ADMINISTRADOR pueden consultar este carnet.");
        }

        var user = await _userRepository.GetByIdAsync(targetUserId);
        if (user is null)
            return null;

        await EnsureCurrentQrAsync(user);
        return await BuildCarnetDtoAsync(user);
    }

    public async Task<PublicCarnetVerificationDto?> VerifyByQrTokenAsync(string qrToken)
    {
        var user = await FindByCurrentQrAsync(qrToken);
        if (user is null)
            return null;

        var primaryRole = ResolvePrimaryRole(user);
        var modalidad = SportifyCategoryRules.ResolveModalityFromSede(user.SedeId, user.Sede?.Nombre, user.Sede?.CodigoOficial);
        var (estado, motivo) = await EvaluateCarnetStatusAsync(user, primaryRole);
        var tieneFoto = !string.IsNullOrWhiteSpace(user.FotoCarnetRuta);

        return new PublicCarnetVerificationDto
        {
            ClubNombre = user.Club?.Nombre,
            NombreCompleto = $"{user.Nombre} {user.Apellido}".Trim(),
            Rol = primaryRole,
            Modalidad = modalidad,
            Categoria = CategoryOf(user, primaryRole),
            EstadoCarnet = estado,
            MotivoEstado = motivo,
            ClubSuspendido = estado == "CLUB_SUSPENDIDO",
            AptoBeneficiosComerciales = estado == "ACTIVO",
            TieneFoto = tieneFoto,
            FotoUrl = tieneFoto ? $"/api/carnet/verify/{user.CarnetQrToken}/photo" : null,
            VerificadoEnColombia = ColombiaClock.Now
        };
    }

    public async Task<VirtualCarnetDto> UploadCarnetPhotoAsync(
        int targetUserId,
        IFormFile file,
        int requesterUserId,
        string requesterRole)
    {
        var role = (requesterRole ?? string.Empty).Trim().ToUpperInvariant();

        // Regla estricta: las fotos del carnet SOLO las cambia el propio usuario y el ADMIN (o SUPERADMIN en soporte)
        if (role != "ADMIN" && role != "SUPERADMIN" && requesterUserId != targetUserId)
        {
            throw new UnauthorizedAccessException(
                "Solo el propio usuario titular o el ADMINISTRADOR están autorizados para cambiar la foto del carnet.");
        }

        FileUploadValidator.EnsureValid(file, allowedExtensions: AllowedPhotoExtensions);

        var user = await _userRepository.GetByIdAsync(targetUserId)
            ?? throw new KeyNotFoundException($"Usuario con Id={targetUserId} no encontrado.");

        var savedFileName = await _fileStorageService.SaveFileAsync(file, "carnet-photos");
        var relativePath = Path.Combine("carnet-photos", savedFileName).Replace("\\", "/");
        var fotoAnterior = user.FotoCarnetRuta;

        user.FotoCarnetRuta = relativePath;
        user.ActualizadoEn = ColombiaClock.Now;

        await _userRepository.UpdateAsync(user);
        await EnsureCurrentQrAsync(user);

        // La foto reemplazada ya no la referencia ningún usuario: se borra para no acumular fotos en el servidor
        if (!string.IsNullOrWhiteSpace(fotoAnterior) && !string.Equals(fotoAnterior, relativePath, StringComparison.OrdinalIgnoreCase))
            StoredFileCleanup.DeleteStoredFiles(_fileStorageService, [fotoAnterior]);

        return await BuildCarnetDtoAsync(user);
    }

    public async Task<(byte[] Content, string ContentType, string FileName)?> GetPhotoByQrTokenAsync(string qrToken)
    {
        var user = await FindByCurrentQrAsync(qrToken);
        if (user is null || string.IsNullOrWhiteSpace(user.FotoCarnetRuta))
            return null;

        var fullPath = _fileStorageService.GetFilePath(user.FotoCarnetRuta);
        if (!File.Exists(fullPath))
            return null;

        var bytes = await File.ReadAllBytesAsync(fullPath);
        var contentType = FileUploadValidator.ResolveContentType(user.FotoCarnetRuta);
        var fileName = Path.GetFileName(user.FotoCarnetRuta);
        return (bytes, contentType, fileName);
    }

    /// <summary>Genera otro código si no hay o si los datos del carnet cambiaron: el anterior deja de servir.</summary>
    private async Task EnsureCurrentQrAsync(Usuario user)
    {
        var huella = FingerprintOf(user);
        if (!string.IsNullOrEmpty(user.CarnetQrToken) && user.CarnetQrHuella == huella)
            return;

        user.CarnetQrToken = await _userRepository.ReplaceCarnetQrAsync(user.Id, huella, CarnetQrTokenGenerator.NewToken());
        user.CarnetQrHuella = huella;
    }

    /// <summary>Titular del código, o null si no existe o sus datos cambiaron después de generarlo.</summary>
    private async Task<Usuario?> FindByCurrentQrAsync(string qrToken)
    {
        var user = await _userRepository.GetByCarnetQrTokenAsync(qrToken);
        return user is not null && user.CarnetQrHuella == FingerprintOf(user) ? user : null;
    }

    public static string FingerprintOf(Usuario u)
    {
        var rol = ResolvePrimaryRole(u);
        return CarnetQrTokenGenerator.Fingerprint(
            $"{u.Nombre} {u.Apellido}".Trim(),
            rol,
            SportifyCategoryRules.ResolveModalityFromSede(u.SedeId, u.Sede?.Nombre, u.Sede?.CodigoOficial),
            CategoryOf(u, rol),
            u.FotoCarnetRuta);
    }

    /// <summary>El carnet del personal no lleva categoría deportiva, aunque la cuenta la tenga guardada de antes.</summary>
    private static string? CategoryOf(Usuario u, string primaryRole) => primaryRole == "MIEMBRO" ? u.Categoria : null;

    private static string ResolvePrimaryRole(Usuario u) =>
        u.UsuarioRoles?
            .Select(ur => ur.Rol?.Nombre)
            .FirstOrDefault(r => !string.IsNullOrWhiteSpace(r)) ?? "MIEMBRO";

    private async Task<(string EstadoCarnet, string Motivo)> EvaluateCarnetStatusAsync(Usuario user, string primaryRole)
    {
        var liquidaciones = await _paymentRepository.GetLiquidacionesByUserAsync(user.Id) ?? [];
        return EvaluateCarnetStatus(user, primaryRole, ColombiaClock.Today, liquidaciones);
    }

    private async Task<VirtualCarnetDto> BuildCarnetDtoAsync(Usuario user)
    {
        var primaryRole = ResolvePrimaryRole(user);
        var modalidad = SportifyCategoryRules.ResolveModalityFromSede(user.SedeId, user.Sede?.Nombre, user.Sede?.CodigoOficial);
        var (estado, motivo) = await EvaluateCarnetStatusAsync(user, primaryRole);
        var tieneFoto = !string.IsNullOrWhiteSpace(user.FotoCarnetRuta);
        var token = user.CarnetQrToken ?? string.Empty;

        return new VirtualCarnetDto
        {
            UsuarioId = user.Id,
            ClubId = user.ClubId,
            ClubNombre = user.Club?.Nombre,
            NombreCompleto = $"{user.Nombre} {user.Apellido}".Trim(),
            Rol = primaryRole,
            Modalidad = modalidad,
            Categoria = CategoryOf(user, primaryRole),
            EstadoCarnet = estado,
            MotivoEstado = motivo,
            ClubSuspendido = estado == "CLUB_SUSPENDIDO",
            AutorizadoEntrenarEnMora = user.AutorizadoEntrenarEnMora,
            TieneFoto = tieneFoto,
            FotoUrl = tieneFoto ? $"/api/carnet/verify/{token}/photo" : null,
            QrToken = token,
            QrVerificationPath = $"/api/carnet/verify/{token}",
            EmitidoEnColombia = ColombiaClock.Now
        };
    }
}
