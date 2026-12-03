using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Sportify.Application.DTOs.SuperAdmin;
using Sportify.Application.Interfaces;
using Sportify.Application.Security;
using Sportify.Domain.Entities;
using Sportify.Domain.Rules;
using Sportify.Domain.Time;

namespace Sportify.Application.Services;

public sealed partial class SuperAdminService : ISuperAdminService
{
    private const decimal MinMonetaryAmountCop = 1_000m;
    private static readonly string[] AllowedLicensePlans = [Club.PlanMensual, Club.PlanSemestral, Club.PlanAnual];
    private static readonly string[] AllowedLicenseStatuses = [Club.EstadoActivo, Club.EstadoSuspendidoPago, Club.EstadoInactivo];
    private static readonly string[] AllowedPaymentMethods = ["TRANSFERENCIA", "PSE", "NEQUI", "TARJETA", "EFECTIVO", "OTRO"];

    private readonly ISuperAdminRepository _repository;

    public SuperAdminService(ISuperAdminRepository repository)
    {
        _repository = repository;
    }

    public Task<SuperAdminPlatformOverviewDto> GetOverviewAsync() =>
        _repository.BuildOverviewAsync(ColombiaClock.Today);

    public Task<ClubDetailedInspectionDto?> GetClubInspectionAsync(int clubId) =>
        _repository.BuildClubInspectionAsync(clubId, ColombiaClock.Today);

    public async Task<ClubLicenseSummaryDto> CreateClubAsync(CreateClubDto dto)
    {
        var nombre = XssSanitizer.ValidateAndSanitize(dto.Nombre, nameof(dto.Nombre));
        var ciudad = XssSanitizer.ValidateAndSanitize(string.IsNullOrWhiteSpace(dto.Ciudad) ? "Bogotá" : dto.Ciudad, nameof(dto.Ciudad));
        var codigo = NormalizeSlug(string.IsNullOrWhiteSpace(dto.Codigo) ? nombre : dto.Codigo);

        if (await _repository.ClubCodeExistsAsync(codigo))
            throw new InvalidOperationException($"Ya existe un club registrado con el código '{codigo}'.");

        var adminCorreo = XssSanitizer.ValidateAndSanitize(dto.AdminCorreo, nameof(dto.AdminCorreo)).Trim();
        if (await _repository.EmailExistsGlobalAsync(adminCorreo))
            throw new InvalidOperationException($"El correo '{adminCorreo}' ya se encuentra registrado en la plataforma.");

        if (string.IsNullOrWhiteSpace(dto.AdminContrasena) || dto.AdminContrasena.Length < 8)
            throw new ArgumentException("La contraseña inicial del administrador debe tener al menos 8 caracteres.");

        var planLicencia = ValidateLicensePlan(dto.PlanLicencia);
        if (dto.ValorLicenciaCOP < 0)
            throw new ArgumentException("El valor de la licencia no puede ser negativo.");
        if (dto.ValorLicenciaCOP > 0 && dto.ValorLicenciaCOP < MinMonetaryAmountCop)
            throw new ArgumentException("Cuando la licencia tiene costo, debe ser de al menos $1.000 COP.");

        var diasGracia = Math.Clamp(dto.DiasGracia, 0, 30);
        var hoy = ColombiaClock.Today;
        var fechaVencimiento = dto.FechaVencimientoLicencia?.Date ?? ResolveNextExpiration(hoy, planLicencia);

        if (dto.PlanEscuelaPrecioCOP < MinMonetaryAmountCop || dto.PlanClubPrecioCOP < MinMonetaryAmountCop)
            throw new ArgumentException("Los planes iniciales de membresía del club deben ser de al menos $1.000 COP.");

        var now = ColombiaClock.Now;
        var club = new Club
        {
            Nombre = nombre,
            Codigo = codigo,
            Nit = XssSanitizer.ValidateAndSanitizeOptional(dto.Nit, nameof(dto.Nit)),
            CorreoContacto = XssSanitizer.ValidateAndSanitizeOptional(dto.CorreoContacto, nameof(dto.CorreoContacto)) ?? adminCorreo,
            TelefonoContacto = XssSanitizer.ValidateAndSanitizeOptional(dto.TelefonoContacto, nameof(dto.TelefonoContacto)),
            Ciudad = ciudad,
            PlanLicencia = planLicencia,
            ValorLicenciaCOP = dto.ValorLicenciaCOP,
            EstadoLicencia = Club.EstadoActivo,
            Activo = true,
            FechaInicioLicencia = hoy,
            FechaVencimientoLicencia = fechaVencimiento,
            DiasGracia = diasGracia,
            CreadoEn = now,
            ActualizadoEn = now
        };

        var sedeEscuela = new Sede
        {
            CodigoOficial = SportifyCategoryRules.ModalidadEscuela,
            Nombre = "ESCUELA",
            Direccion = $"Sede Formativa Escuela - {nombre}",
            Ciudad = ciudad,
            Telefono = club.TelefonoContacto,
            Activo = true,
            CreadoEn = now
        };

        var sedeClub = new Sede
        {
            CodigoOficial = SportifyCategoryRules.ModalidadClub,
            Nombre = "CLUB",
            Direccion = $"Sede Competitiva Club - {nombre}",
            Ciudad = ciudad,
            Telefono = club.TelefonoContacto,
            Activo = true,
            CreadoEn = now
        };

        var planesIniciales = new List<PlanMembresia>
        {
            new()
            {
                Nombre = "Plan Escuela Mensual",
                Descripcion = $"Formación deportiva modalidad ESCUELA ({nombre})",
                PrecioCOP = dto.PlanEscuelaPrecioCOP,
                DuracionDias = 30,
                Activo = true,
                CreadoEn = now
            },
            new()
            {
                Nombre = "Plan Club Competitivo",
                Descripcion = $"Entrenamiento competitivo modalidad CLUB ({nombre})",
                PrecioCOP = dto.PlanClubPrecioCOP,
                DuracionDias = 30,
                Activo = true,
                CreadoEn = now
            }
        };

        var tipoDoc = SportifyCategoryRules.ValidateDocumentType(dto.AdminTipoDocumento);
        var (numDoc, esProv) = SportifyCategoryRules.NormalizeDocumentForWrite(dto.AdminNumeroDocumento);

        var adminInicial = new Usuario
        {
            Nombre = XssSanitizer.ValidateAndSanitize(dto.AdminNombre, nameof(dto.AdminNombre)),
            Apellido = XssSanitizer.ValidateAndSanitize(dto.AdminApellido, nameof(dto.AdminApellido)),
            Correo = adminCorreo,
            ContrasenaHash = BCrypt.Net.BCrypt.HashPassword(dto.AdminContrasena),
            TipoDocumento = tipoDoc,
            NumeroDocumento = numDoc,
            RequiereActualizarDocumento = esProv,
            PreferenciaTema = SportifyCategoryRules.ThemeSystem,
            Activo = true,
            CreadoEn = now,
            ActualizadoEn = now
        };

        var created = await _repository.ProvisionClubWithDefaultsAsync(
            club,
            sedeEscuela,
            sedeClub,
            planesIniciales,
            adminInicial);

        var overview = await _repository.BuildOverviewAsync(hoy);
        return overview.Clubes.First(c => c.Id == created.Id);
    }

    public async Task<ClubLicenseSummaryDto> UpdateClubAsync(int clubId, UpdateClubLicenseDto dto)
    {
        var club = await _repository.GetClubByIdAsync(clubId)
            ?? throw new KeyNotFoundException($"El club con Id={clubId} no existe.");

        var planLicencia = ValidateLicensePlan(dto.PlanLicencia);
        if (dto.ValorLicenciaCOP < 0)
            throw new ArgumentException("El valor de la licencia no puede ser negativo.");
        if (dto.ValorLicenciaCOP > 0 && dto.ValorLicenciaCOP < MinMonetaryAmountCop)
            throw new ArgumentException("Cuando la licencia tiene costo, debe ser de al menos $1.000 COP.");

        club.Nombre = XssSanitizer.ValidateAndSanitize(dto.Nombre, nameof(dto.Nombre));
        club.Nit = XssSanitizer.ValidateAndSanitizeOptional(dto.Nit, nameof(dto.Nit));
        club.CorreoContacto = XssSanitizer.ValidateAndSanitizeOptional(dto.CorreoContacto, nameof(dto.CorreoContacto));
        club.TelefonoContacto = XssSanitizer.ValidateAndSanitizeOptional(dto.TelefonoContacto, nameof(dto.TelefonoContacto));
        club.Ciudad = XssSanitizer.ValidateAndSanitize(dto.Ciudad, nameof(dto.Ciudad));
        club.PlanLicencia = planLicencia;
        club.ValorLicenciaCOP = dto.ValorLicenciaCOP;
        club.FechaVencimientoLicencia = dto.FechaVencimientoLicencia.Date;
        club.DiasGracia = Math.Clamp(dto.DiasGracia, 0, 30);
        club.ActualizadoEn = ColombiaClock.Now;

        await _repository.UpdateClubAsync(club);

        var overview = await _repository.BuildOverviewAsync(ColombiaClock.Today);
        return overview.Clubes.First(c => c.Id == clubId);
    }

    public async Task<ClubCascadeStatusResultDto> SetClubCascadeStatusAsync(int clubId, SetClubCascadeStatusDto dto)
    {
        var club = await _repository.GetClubByIdAsync(clubId)
            ?? throw new KeyNotFoundException($"El club con Id={clubId} no existe.");

        var motivo = XssSanitizer.ValidateAndSanitizeOptional(dto.Motivo, nameof(dto.Motivo));
        if (!dto.Activo && string.IsNullOrWhiteSpace(motivo))
        {
            throw new ArgumentException("Debes indicar el motivo de la suspensión en cascada (por ejemplo, falta de pago de licencia).");
        }

        string nuevoEstado;
        if (dto.Activo)
        {
            nuevoEstado = Club.EstadoActivo;
            club.MotivoSuspension = null;
        }
        else
        {
            var requested = string.IsNullOrWhiteSpace(dto.EstadoLicencia)
                ? Club.EstadoSuspendidoPago
                : dto.EstadoLicencia.Trim().ToUpperInvariant();
            if (!AllowedLicenseStatuses.Contains(requested) || requested == Club.EstadoActivo)
                nuevoEstado = Club.EstadoSuspendidoPago;
            else
                nuevoEstado = requested;

            club.MotivoSuspension = motivo;
        }

        club.Activo = dto.Activo;
        club.EstadoLicencia = nuevoEstado;
        club.ActualizadoEn = ColombiaClock.Now;

        await _repository.UpdateClubAsync(club);

        var (totalUsuarios, totalAdmins) = await _repository.CountClubUsersAsync(clubId);
        var mensaje = dto.Activo
            ? $"Club '{club.Nombre}' reactivado. Se restauró el acceso de {totalUsuarios} usuario(s) ({totalAdmins} administrador(es)) y la vigencia operativa de sus carnets QR."
            : $"Club '{club.Nombre}' suspendido en cascada ({nuevoEstado}). Se bloqueó en tiempo real el acceso de {totalUsuarios} usuario(s) ({totalAdmins} administrador(es)) y sus carnets QR.";

        return new ClubCascadeStatusResultDto
        {
            ClubId = club.Id,
            ClubNombre = club.Nombre,
            Activo = club.Activo,
            EstadoLicencia = club.EstadoLicencia,
            MotivoSuspension = club.MotivoSuspension,
            UsuariosAfectadosEnCascada = totalUsuarios,
            AdminsEnClub = totalAdmins,
            Mensaje = mensaje
        };
    }

    public async Task<ClubAdminAccountDto> CreateClubAdminAsync(int clubId, CreateClubAdminDto dto)
    {
        var club = await _repository.GetClubByIdAsync(clubId)
            ?? throw new KeyNotFoundException($"El club con Id={clubId} no existe.");

        var correo = XssSanitizer.ValidateAndSanitize(dto.Correo, nameof(dto.Correo)).Trim();
        if (await _repository.EmailExistsGlobalAsync(correo))
            throw new InvalidOperationException($"El correo '{correo}' ya se encuentra registrado en la plataforma.");

        if (string.IsNullOrWhiteSpace(dto.Contrasena) || dto.Contrasena.Length < 8)
            throw new ArgumentException("La contraseña inicial debe tener al menos 8 caracteres.");

        var tipoDoc = SportifyCategoryRules.ValidateDocumentType(dto.TipoDocumento);
        var (numDoc, esProv) = SportifyCategoryRules.NormalizeDocumentForWrite(dto.NumeroDocumento);
        var now = ColombiaClock.Now;

        var admin = new Usuario
        {
            ClubId = club.Id,
            Nombre = XssSanitizer.ValidateAndSanitize(dto.Nombre, nameof(dto.Nombre)),
            Apellido = XssSanitizer.ValidateAndSanitize(dto.Apellido, nameof(dto.Apellido)),
            Correo = correo,
            ContrasenaHash = BCrypt.Net.BCrypt.HashPassword(dto.Contrasena),
            TipoDocumento = tipoDoc,
            NumeroDocumento = numDoc,
            RequiereActualizarDocumento = esProv,
            PreferenciaTema = SportifyCategoryRules.ThemeSystem,
            Activo = true,
            CreadoEn = now,
            ActualizadoEn = now
        };

        var saved = await _repository.CreateClubAdminAsync(club.Id, admin);
        return new ClubAdminAccountDto
        {
            Id = saved.Id,
            ClubId = club.Id,
            NombreCompleto = $"{saved.Nombre} {saved.Apellido}".Trim(),
            Correo = saved.Correo,
            Activo = saved.Activo,
            CreadoEn = saved.CreadoEn
        };
    }

    public async Task<ClubAdminAccountDto> SetClubAdminStatusAsync(int clubId, int adminId, SetClubAdminStatusDto dto)
    {
        var club = await _repository.GetClubByIdAsync(clubId)
            ?? throw new KeyNotFoundException($"El club con Id={clubId} no existe.");

        var admin = await _repository.GetClubAdminByIdAsync(clubId, adminId)
            ?? throw new KeyNotFoundException($"El administrador con Id={adminId} no pertenece al club '{club.Nombre}'.");

        admin.Activo = dto.Activo;
        admin.ActualizadoEn = ColombiaClock.Now;
        await _repository.UpdateUserAsync(admin);

        if (!dto.Activo && dto.SuspenderTodoElClubEnCascada)
        {
            var motivo = XssSanitizer.ValidateAndSanitizeOptional(dto.Motivo, nameof(dto.Motivo))
                         ?? $"Suspensión en cascada aplicada desde administrador {admin.Correo}";
            club.Activo = false;
            club.EstadoLicencia = Club.EstadoSuspendidoPago;
            club.MotivoSuspension = motivo;
            club.ActualizadoEn = ColombiaClock.Now;
            await _repository.UpdateClubAsync(club);
        }

        return new ClubAdminAccountDto
        {
            Id = admin.Id,
            ClubId = clubId,
            NombreCompleto = $"{admin.Nombre} {admin.Apellido}".Trim(),
            Correo = admin.Correo,
            Activo = admin.Activo,
            CreadoEn = admin.CreadoEn
        };
    }

    public async Task ResetClubAdminPasswordAsync(int clubId, int adminId, ResetClubAdminPasswordDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.NuevaContrasena) || dto.NuevaContrasena.Length < 8)
            throw new ArgumentException("La nueva contraseña debe tener al menos 8 caracteres.");

        var admin = await _repository.GetClubAdminByIdAsync(clubId, adminId)
            ?? throw new KeyNotFoundException("No se encontró el administrador solicitado en este club.");

        admin.ContrasenaHash = BCrypt.Net.BCrypt.HashPassword(dto.NuevaContrasena);
        admin.IntentosFallidos = 0;
        admin.BloqueadoHasta = null;
        admin.SolicitaCambioClave = false;
        admin.ActualizadoEn = ColombiaClock.Now;

        await _repository.UpdateUserAsync(admin);
    }

    public async Task<IReadOnlyList<LicensePaymentDto>> GetLicensePaymentsAsync(int? clubId = null)
    {
        var items = await _repository.GetLicensePaymentsAsync(clubId);
        return items.Select(MapPaymentToDto).ToList();
    }

    public async Task<LicensePaymentDto> RegisterLicensePaymentAsync(
        int clubId,
        RegisterLicensePaymentDto dto,
        int superAdminUserId,
        string superAdminEmail)
    {
        var club = await _repository.GetClubByIdAsync(clubId)
            ?? throw new KeyNotFoundException($"El club con Id={clubId} no existe.");

        if (dto.MontoCOP < MinMonetaryAmountCop)
            throw new ArgumentException("El monto del pago de licencia debe ser de al menos $1.000 COP.");

        var plan = ValidateLicensePlan(dto.PlanLicencia);
        var periodo = XssSanitizer.ValidateAndSanitize(dto.PeriodoCubierto, nameof(dto.PeriodoCubierto));
        var metodo = string.IsNullOrWhiteSpace(dto.MetodoPago)
            ? "TRANSFERENCIA"
            : dto.MetodoPago.Trim().ToUpperInvariant();
        if (!AllowedPaymentMethods.Contains(metodo))
            throw new ArgumentException($"Método de pago '{dto.MetodoPago}' no válido.");

        var hoy = ColombiaClock.Today;
        var vencimientoAnterior = club.FechaVencimientoLicencia.Date;
        var baseRenovacion = vencimientoAnterior > hoy ? vencimientoAnterior : hoy;
        var nuevaFechaVencimiento = dto.NuevaFechaVencimiento?.Date ?? ResolveNextExpiration(baseRenovacion, plan);
        if (nuevaFechaVencimiento < hoy)
            throw new ArgumentException("La nueva fecha de vencimiento de licencia no puede ser anterior a hoy.");

        var now = ColombiaClock.Now;
        var pago = new PagoLicenciaClub
        {
            ClubId = club.Id,
            MontoCOP = dto.MontoCOP,
            PlanLicencia = plan,
            PeriodoCubierto = periodo,
            MetodoPago = metodo,
            Referencia = XssSanitizer.ValidateAndSanitizeOptional(dto.Referencia, nameof(dto.Referencia)),
            FechaPago = now,
            FechaVencimientoAnterior = vencimientoAnterior,
            NuevaFechaVencimiento = nuevaFechaVencimiento,
            Observaciones = XssSanitizer.ValidateAndSanitizeOptional(dto.Observaciones, nameof(dto.Observaciones)),
            RegistradoPorId = superAdminUserId > 0 ? superAdminUserId : null,
            RegistradoPorNombre = string.IsNullOrWhiteSpace(superAdminEmail) ? "SUPERADMIN" : superAdminEmail,
            CreadoEn = now
        };

        club.PlanLicencia = plan;
        club.FechaVencimientoLicencia = nuevaFechaVencimiento;
        if (dto.ReactivarClubAutomaticamente && !club.EstaOperativo)
        {
            club.Activo = true;
            club.EstadoLicencia = Club.EstadoActivo;
            club.MotivoSuspension = null;
        }
        club.ActualizadoEn = now;

        var saved = await _repository.AddLicensePaymentAsync(pago, club);
        saved.Club = club;
        return MapPaymentToDto(saved);
    }

    public static string NormalizeSlug(string raw)
    {
        var clean = XssSanitizer.ValidateAndSanitize(raw, "Codigo").Trim().ToLowerInvariant();
        var normalized = clean.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);
        foreach (var ch in normalized)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (category == UnicodeCategory.NonSpacingMark)
                continue;

            if (char.IsAsciiLetterOrDigit(ch))
                sb.Append(ch);
            else if (ch is ' ' or '-' or '_' or '.')
                sb.Append('-');
        }

        var slug = MultiDashRegex().Replace(sb.ToString(), "-").Trim('-');
        if (slug.Length < 2)
            throw new ArgumentException("El código identificador del club debe contener al menos 2 letras o números.");

        return slug.Length > 80 ? slug[..80].TrimEnd('-') : slug;
    }

    private static string ValidateLicensePlan(string? rawPlan)
    {
        var plan = string.IsNullOrWhiteSpace(rawPlan) ? Club.PlanMensual : rawPlan.Trim().ToUpperInvariant();
        if (!AllowedLicensePlans.Contains(plan))
            throw new ArgumentException($"El plan de licencia '{rawPlan}' no es válido. Usa MENSUAL, SEMESTRAL o ANUAL.");
        return plan;
    }

    private static DateTime ResolveNextExpiration(DateTime baseDate, string planLicencia) =>
        planLicencia switch
        {
            Club.PlanSemestral => baseDate.Date.AddMonths(6),
            Club.PlanAnual => baseDate.Date.AddYears(1),
            _ => baseDate.Date.AddMonths(1)
        };

    private static LicensePaymentDto MapPaymentToDto(PagoLicenciaClub p) => new()
    {
        Id = p.Id,
        ClubId = p.ClubId,
        ClubNombre = p.Club?.Nombre ?? string.Empty,
        MontoCOP = p.MontoCOP,
        PlanLicencia = p.PlanLicencia,
        PeriodoCubierto = p.PeriodoCubierto,
        MetodoPago = p.MetodoPago,
        Referencia = p.Referencia,
        FechaPago = p.FechaPago,
        FechaVencimientoAnterior = p.FechaVencimientoAnterior,
        NuevaFechaVencimiento = p.NuevaFechaVencimiento,
        Observaciones = p.Observaciones,
        RegistradoPorId = p.RegistradoPorId,
        RegistradoPorNombre = p.RegistradoPorNombre
    };

    [GeneratedRegex("-{2,}")]
    private static partial Regex MultiDashRegex();
}
