using System;
using System.Linq;
using System.Threading.Tasks;
using Sportify.Application.Interfaces;
using Sportify.Application.DTOs.MemberProfile;
using Sportify.Domain.Rules;
using Sportify.Domain.Time;

namespace Sportify.Application.Services;

public class MemberProfileService : IMemberProfileService
{
    private readonly IMemberProfileRepository _repository;
    private readonly IUserRepository _userRepository;
    private readonly IMemberAccountLock _accountLock;

    public MemberProfileService(
        IMemberProfileRepository repository,
        IUserRepository userRepository,
        IMemberAccountLock? accountLock = null)
    {
        _repository = repository;
        _userRepository = userRepository;
        _accountLock = accountLock ?? NoMemberAccountLock.Instance;
    }

    public async Task<MemberProfileDto?> GetProfileAsync(int userId)
    {
        var user = await _repository.GetUserByIdAsync(userId);
        if (user == null) return null;

        var modalidad = Sportify.Domain.Rules.SportifyCategoryRules.ResolveModalityFromSede(user.SedeId, user.Sede?.Nombre);
        var (numDoc, esProv) = Sportify.Domain.Rules.SportifyCategoryRules.NormalizeOrGenerateProvisionalDocument(user.NumeroDocumento, user.Id);

        return new MemberProfileDto
        {
            Id = user.Id,
            Nombre = user.Nombre,
            Apellido = user.Apellido,
            Correo = user.Correo,
            TipoDocumento = string.IsNullOrWhiteSpace(user.TipoDocumento) ? "CC" : user.TipoDocumento,
            NumeroDocumento = numDoc,
            RequiereActualizarDocumento = user.RequiereActualizarDocumento || esProv,
            Modalidad = modalidad,
            Categoria = SportifyCategoryRules.ResolveMemberCategory(user),
            Edad = Sportify.Domain.Rules.SportifyCategoryRules.CalculateAge(user.FechaNacimiento),
            PreferenciaTema = Sportify.Domain.Rules.SportifyCategoryRules.StoredThemePreferenceOrSystem(user.PreferenciaTema),
            Activo = user.Activo,
            FechaNacimiento = user.FechaNacimiento
        };
    }

    public async Task<bool> UpdateThemePreferenceAsync(int userId, string preferenciaTema)
    {
        var user = await _repository.GetUserByIdAsync(userId);
        if (user == null) return false;

        user.PreferenciaTema = Sportify.Domain.Rules.SportifyCategoryRules.NormalizeThemePreference(preferenciaTema);
        user.ActualizadoEn = ColombiaClock.Now;
        await _repository.UpdateUserAsync(user);
        return true;
    }

    public async Task<bool> UpdateDocumentAsync(int userId, string tipoDocumento, string numeroDocumento)
    {
        if (string.IsNullOrWhiteSpace(numeroDocumento) || numeroDocumento.Trim().StartsWith("PROV-", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Debe ingresar un número de documento real y definitivo.");

        var tipo = Sportify.Domain.Rules.SportifyCategoryRules.ValidateDocumentType(tipoDocumento);
        var numero = Sportify.Domain.Rules.SportifyCategoryRules.ValidateDocumentNumber(numeroDocumento);

        return await _accountLock.ForAccountsAsync(() => UpdateDocumentLockedAsync(userId, tipo, numero));
    }

    private async Task<bool> UpdateDocumentLockedAsync(int userId, string tipo, string numero)
    {
        var user = await _repository.GetUserByIdAsync(userId);
        if (user == null) return false;

        if (numero != user.NumeroDocumento)
            await _userRepository.EnsureDocumentIsFreeAsync(numero, userId);

        user.TipoDocumento = tipo;
        user.NumeroDocumento = numero;
        user.RequiereActualizarDocumento = false;
        user.ActualizadoEn = ColombiaClock.Now;
        await _repository.UpdateUserAsync(user);
        return true;
    }

    public async Task<bool> UpdateBirthDateAsync(int userId, DateTime? fechaNacimiento)
    {
        var user = await _repository.GetUserByIdAsync(userId);
        if (user == null) return false;

        user.FechaNacimiento = Sportify.Domain.Rules.SportifyCategoryRules.ValidateBirthDate(fechaNacimiento);
        user.ActualizadoEn = ColombiaClock.Now;
        await _repository.UpdateUserAsync(user);
        return true;
    }

    public async Task<bool> ChangePasswordAsync(int userId, string currentPassword, string newPassword)
    {
        var user = await _repository.GetUserByIdAsync(userId);
        if (user == null) return false;

        if (!BCrypt.Net.BCrypt.Verify(currentPassword, user.ContrasenaHash))
            return false;

        user.ContrasenaHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
        await _repository.UpdateUserAsync(user);

        return true;
    }

    public async Task<MemberPaymentsDto> GetPaymentsAsync(int userId)
    {
        var membershipsDomain = await _repository.GetMembershipsByUserIdAsync(userId);
        var paymentsDomain = await _repository.GetPaymentsByUserIdAsync(userId);

        var memberships = membershipsDomain.Select(m => new MembershipDto
        {
            Id = m.Id,
            Plan = m.PlanMembresia?.Nombre ?? string.Empty,
            Estado = m.Estado.ToString(),
            FechaInicio = m.FechaInicio,
            FechaFin = m.FechaFin
        }).ToList();

        var payments = paymentsDomain.Select(p => new PaymentDto
        {
            Id = p.Id,
            MontoCOP = p.MontoCOP,
            Estado = p.Estado.ToString(),
            FechaPago = p.FechaPago,
            Plan = p.Membresia?.PlanMembresia?.Nombre ?? string.Empty,
            TipoPago = p.TipoPago.ToString(),
            Concepto = p.DescripcionConcepto,
            FechaAprobacion = p.FechaAprobacion,
            ComentarioRechazo = p.ComentarioRechazo,
            TieneComprobante = p.Comprobante != null
        }).ToList();

        return new MemberPaymentsDto
        {
            Memberships = memberships,
            Payments = payments
        };
    }

    public async Task<MemberActivitiesDto> GetActivitiesAsync(int userId)
    {
        // Los entrenamientos se guardan en hora de Colombia: con UTC dejaban de ser próximos cinco horas antes.
        // Son los mismos de su calendario: los de su categoría y los generales
        var user = await _repository.GetUserByIdAsync(userId);
        var categoria = user == null ? null : SportifyCategoryRules.ResolveMemberCategory(user);
        var trainingsDomain = (await _repository.GetUpcomingTrainingsAsync(ColombiaClock.Now))
            .Where(e => categoria == null || SportifyCategoryRules.IsTrainingForCategory(e.Categoria, categoria));
        var attendancesDomain = await _repository.GetAttendancesByUserIdAsync(userId);
        var competitionsDomain = await _repository.GetCompetitionsByUserIdAsync(userId);

        var upcomingTrainings = trainingsDomain.Select(e => new UpcomingTrainingDto
        {
            Id = e.Id,
            Titulo = e.Titulo,
            FechaHora = e.FechaHora,
            FechaFin = e.FechaFin,
            Tipo = "ENTRENAMIENTO"
        }).ToList();

        var attendances = attendancesDomain.Select(a => new AttendanceDto
        {
            Titulo = a.Entrenamiento?.Titulo ?? string.Empty,
            FechaHora = a.Entrenamiento?.FechaHora ?? DateTime.MinValue,
            Observaciones = a.Observaciones ?? string.Empty,
            Estado = a.Estado.ToString(),
            Tipo = "ASISTENCIA_ENTRENAMIENTO"
        }).ToList();

        var competitions = competitionsDomain.Select(i => new CompetitionDto
        {
            InscripcionId = i.Id,
            CompetenciaId = i.CompetenciaId,
            Nombre = i.Competencia?.Nombre ?? string.Empty,
            FechaInicio = i.Competencia?.FechaInicio ?? DateTime.MinValue,
            Ubicacion = i.Competencia?.Ubicacion ?? string.Empty,
            EstadoInscripcion = i.Estado.ToString(),
            Tipo = "COMPETENCIA"
        }).ToList();

        return new MemberActivitiesDto
        {
            UpcomingTrainings = upcomingTrainings,
            Attendances = attendances,
            Competitions = competitions
        };
    }
}
