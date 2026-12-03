using Sportify.Application.DTOs.MedicalRecords;
using Sportify.Application.Interfaces;
using Sportify.Application.Security;
using Sportify.Domain.Entities;
using Sportify.Domain.Rules;
using Sportify.Domain.Time;

namespace Sportify.Application.Services;

public class MedicalRecordService : IMedicalRecordService
{
    public static readonly IReadOnlySet<string> ValidBloodTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "A+", "A-", "B+", "B-", "AB+", "AB-", "O+", "O-"
    };

    private readonly IMedicalRecordRepository _repository;
    private readonly IUserRepository _userRepository;
    private readonly IMemberAccountLock _accountLock;

    public MedicalRecordService(
        IMedicalRecordRepository repository,
        IUserRepository userRepository,
        IMemberAccountLock? accountLock = null)
    {
        _repository = repository;
        _userRepository = userRepository;
        _accountLock = accountLock ?? NoMemberAccountLock.Instance;
    }

    public async Task<MedicalRecordDto?> GetByUserIdAsync(int targetUserId, int requesterUserId, string requesterRole)
    {
        var role = (requesterRole ?? string.Empty).Trim().ToUpperInvariant();

        // Visibilidad estricta: bloqueado para CONTADOR y para terceros
        if (role == "CONTADOR")
        {
            throw new UnauthorizedAccessException("El rol CONTADOR no tiene autorización para visualizar fichas médicas.");
        }

        var isAllowedViewer = role is "ADMIN" or "SUPERADMIN" or "ENTRENADOR" ||
                              (role == "MIEMBRO" && requesterUserId == targetUserId);

        if (!isAllowedViewer)
        {
            throw new UnauthorizedAccessException("No tiene autorización para consultar la ficha médica de otro miembro.");
        }

        // El entrenador consulta las fichas de los deportistas, no las del personal del club (ADMIN, CONTADOR...)
        if (role == "ENTRENADOR")
        {
            var titular = await _userRepository.GetByIdAsync(targetUserId);
            var esDeportista = titular?.UsuarioRoles?.Any(ur =>
                string.Equals(ur.Rol?.Nombre, "MIEMBRO", StringComparison.OrdinalIgnoreCase)) == true;

            if (!esDeportista)
            {
                throw new UnauthorizedAccessException(
                    "El ENTRENADOR solo puede consultar fichas médicas de deportistas (rol MIEMBRO).");
            }
        }

        var ficha = await _repository.GetByUsuarioIdAsync(targetUserId);
        if (ficha is null)
            return null;

        return MapToDto(ficha);
    }

    public async Task<MedicalRecordDto> UpsertAsync(
        int targetUserId,
        SaveMedicalRecordDto dto,
        int requesterUserId,
        string requesterRole)
    {
        var role = (requesterRole ?? string.Empty).Trim().ToUpperInvariant();

        // Creación y edición: exclusivamente ADMIN (o SUPERADMIN en soporte) y el propio MIEMBRO (ENTRENADOR y CONTADOR no pueden editar)
        var canEdit = role is "ADMIN" or "SUPERADMIN" || (role == "MIEMBRO" && requesterUserId == targetUserId);
        if (!canEdit)
        {
            throw new UnauthorizedAccessException(
                "Solo el ADMINISTRADOR y el propio MIEMBRO titular están autorizados para crear o editar la ficha médica.");
        }

        return await _accountLock.ForAccountsAsync(() => UpsertLockedAsync(targetUserId, dto));
    }

    // Cambia el documento de la cuenta y la ficha: se guardan juntos, o ninguno
    private async Task<MedicalRecordDto> UpsertLockedAsync(int targetUserId, SaveMedicalRecordDto dto)
    {
        if (dto.Acudientes is null || dto.Acudientes.Count is < 1 or > 2)
        {
            throw new InvalidOperationException("La ficha médica exige registrar mínimo 1 y máximo 2 acudientes.");
        }

        var usuario = await _userRepository.GetByIdAsync(targetUserId)
            ?? throw new KeyNotFoundException($"El miembro con Id={targetUserId} no existe.");

        var tipoDocMiembro = SportifyCategoryRules.ValidateDocumentType(dto.TipoDocumento);
        // La identificación de la ficha pasa al NumeroDocumento del usuario: misma regla que el documento (CC o TI real)
        var identificacionMiembro = SportifyCategoryRules.ValidateDocumentNumber(
            ValidateNonEmpty(dto.Identificacion, "Identificación del miembro"), "número de identificación del miembro");
        if (identificacionMiembro != usuario.NumeroDocumento)
            await _userRepository.EnsureDocumentIsFreeAsync(identificacionMiembro, targetUserId);

        var tipoSangreMiembro = ValidateBloodType(dto.TipoSangre, "miembro");
        var eps = XssSanitizer.ValidateAndSanitize(dto.Eps, nameof(dto.Eps));
        var apellidos = XssSanitizer.ValidateAndSanitize(dto.Apellidos, nameof(dto.Apellidos));
        var poliza = XssSanitizer.ValidateAndSanitizeOptional(dto.PolizaSeguro, nameof(dto.PolizaSeguro));

        var acudientes = new List<Acudiente>();
        for (var i = 0; i < dto.Acudientes.Count; i++)
        {
            var g = dto.Acudientes[i];
            var gNombres = XssSanitizer.ValidateAndSanitize(g.Nombres, $"Acudientes[{i}].Nombres");
            var gApellidos = XssSanitizer.ValidateAndSanitize(g.Apellidos, $"Acudientes[{i}].Apellidos");
            var gTelefono = ValidateNonEmpty(g.Telefono, $"Teléfono del acudiente #{i + 1}");
            var gTipoDoc = SportifyCategoryRules.ValidateDocumentType(g.TipoDocumento);
            var gIdentificacion = SportifyCategoryRules.ValidateDocumentNumber(
                ValidateNonEmpty(g.Identificacion, $"Identificación del acudiente #{i + 1}"),
                $"número de identificación del acudiente #{i + 1}");
            var gSangre = ValidateBloodType(g.TipoSangre, $"acudiente #{i + 1}");

            acudientes.Add(new Acudiente
            {
                Orden = i + 1,
                Nombres = gNombres,
                Apellidos = gApellidos,
                Telefono = gTelefono,
                TipoDocumento = gTipoDoc,
                Identificacion = gIdentificacion,
                TipoSangre = gSangre
            });
        }

        var ficha = new FichaMedica
        {
            UsuarioId = targetUserId,
            Usuario = usuario,
            Apellidos = apellidos,
            TipoDocumento = tipoDocMiembro,
            Identificacion = identificacionMiembro,
            TipoSangre = tipoSangreMiembro,
            Eps = eps,
            PolizaSeguro = poliza,
            ActualizadoEn = ColombiaClock.Now,
            Acudientes = acudientes
        };

        // La identificación ya se validó como documento real: queda como documento definitivo del usuario
        usuario.TipoDocumento = tipoDocMiembro;
        usuario.NumeroDocumento = identificacionMiembro;
        usuario.RequiereActualizarDocumento = false;
        usuario.Apellido = apellidos;
        usuario.ActualizadoEn = ColombiaClock.Now;
        await _userRepository.UpdateAsync(usuario);

        var saved = await _repository.UpsertAsync(ficha);
        saved.Usuario ??= usuario;
        return MapToDto(saved);
    }

    private static string ValidateNonEmpty(string? value, string fieldLabel)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException($"El campo '{fieldLabel}' es obligatorio.");

        return value.Trim();
    }

    private static string ValidateBloodType(string? bloodType, string ownerLabel)
    {
        if (string.IsNullOrWhiteSpace(bloodType) || !ValidBloodTypes.Contains(bloodType.Trim()))
        {
            throw new ArgumentException(
                $"El tipo de sangre del {ownerLabel} ('{bloodType}') no es válido. Valores permitidos: A+, A-, B+, B-, AB+, AB-, O+, O-.");
        }

        return bloodType.Trim().ToUpperInvariant();
    }

    private static MedicalRecordDto MapToDto(FichaMedica f) => new()
    {
        Id = f.Id,
        UsuarioId = f.UsuarioId,
        NombresMiembro = f.Usuario?.Nombre ?? string.Empty,
        Apellidos = f.Apellidos,
        TipoDocumento = f.TipoDocumento,
        Identificacion = f.Identificacion,
        TipoSangre = f.TipoSangre,
        Eps = f.Eps,
        PolizaSeguro = f.PolizaSeguro,
        ActualizadoEn = f.ActualizadoEn,
        Acudientes = f.Acudientes
            .OrderBy(a => a.Orden)
            .Select(a => new GuardianDto
            {
                Orden = a.Orden,
                Nombres = a.Nombres,
                Apellidos = a.Apellidos,
                Telefono = a.Telefono,
                TipoDocumento = a.TipoDocumento,
                Identificacion = a.Identificacion,
                TipoSangre = a.TipoSangre
            })
            .ToList()
    };
}
