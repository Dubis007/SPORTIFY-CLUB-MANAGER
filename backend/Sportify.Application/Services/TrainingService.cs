using Sportify.Application.DTOs.Trainings;
using Sportify.Application.Interfaces;
using Sportify.Application.Security;
using Sportify.Domain.Entities;
using Sportify.Domain.Enums;
using Sportify.Domain.Rules;
using Sportify.Domain.Time;

namespace Sportify.Application.Services;

public class TrainingService : ITrainingService
{
    private readonly ITrainingRepository _repository;
    private readonly IPdfReportRenderer? _pdfReportRenderer;
    private readonly IMemberAccountLock _accountLock;

    public TrainingService(
        ITrainingRepository repository,
        IPdfReportRenderer? pdfReportRenderer = null,
        IMemberAccountLock? accountLock = null)
    {
        _repository = repository;
        _pdfReportRenderer = pdfReportRenderer;
        _accountLock = accountLock ?? NoMemberAccountLock.Instance;
    }

    public async Task<IEnumerable<TrainingDto>> GetAllAsync(
        int? requesterUserId = null,
        string? requesterRole = null,
        int? year = null,
        int? month = null,
        string? categoria = null,
        bool onlyUpcoming = false)
    {
        var trainings = await _repository.GetAllActiveAsync();
        var role = (requesterRole ?? string.Empty).Trim().ToUpperInvariant();

        // Regla de Calendario Deportivo por Rol:
        // - ADMIN: visualiza todos los entrenamientos del mes.
        // - ENTRENADOR: visualiza únicamente los entrenamientos asignados a él.
        // - MIEMBRO: visualiza únicamente los entrenamientos de su categoría (o generales de su modalidad).
        if (role == "ENTRENADOR" && requesterUserId.HasValue)
        {
            trainings = trainings.Where(e => e.EntrenadorId == requesterUserId.Value).ToList();
        }
        else if (role == "MIEMBRO" && requesterUserId.HasValue)
        {
            var member = await _repository.GetUserByIdAsync(requesterUserId.Value);
            if (member != null)
            {
                var memberCat = SportifyCategoryRules.ResolveMemberCategory(member);
                trainings = trainings
                    .Where(e => SportifyCategoryRules.IsTrainingForCategory(e.Categoria, memberCat))
                    .ToList();
            }
        }

        if (year.HasValue)
            trainings = trainings.Where(e => e.FechaHora.Year == year.Value).ToList();

        if (month.HasValue)
            trainings = trainings.Where(e => e.FechaHora.Month == month.Value).ToList();

        if (!string.IsNullOrWhiteSpace(categoria))
        {
            var requestedCats = ParseCategoryFilter(categoria);
            if (requestedCats.Count > 0)
            {
                trainings = trainings.Where(e =>
                    !string.IsNullOrWhiteSpace(e.Categoria) &&
                    requestedCats.Contains(e.Categoria.ToUpperInvariant())).ToList();
            }
        }

        if (onlyUpcoming)
        {
            // Una sesión sigue en «Mis Próximos Entrenamientos» hasta que termina (FechaFin >= ahora en Colombia).
            var ahoraColombia = ColombiaClock.Now;
            return trainings
                .Where(e => e.FechaFin >= ahoraColombia)
                .OrderBy(e => e.FechaHora)
                .Select(e => MapToDto(e))
                .ToList();
        }

        return trainings.OrderByDescending(e => e.FechaHora).Select(e => MapToDto(e)).ToList();
    }

    public async Task<TrainingFormOptionsDto> GetFormOptionsAsync(int? actingCoachId = null)
    {
        var sedes = await _repository.GetActiveSedesAsync();
        var entrenadores = await _repository.GetActiveCoachesAsync();

        if (actingCoachId is int coachId)
            entrenadores = entrenadores.Where(u => u.Id == coachId).ToList();

        return new TrainingFormOptionsDto
        {
            Sedes = sedes
                .Select(s => new TrainingOptionDto { Id = s.Id, Nombre = s.Nombre })
                .OrderBy(o => o.Nombre, StringComparer.CurrentCultureIgnoreCase)
                .ToList(),
            Entrenadores = entrenadores
                .Select(u => new TrainingOptionDto { Id = u.Id, Nombre = NombreCompleto(u) })
                .OrderBy(o => o.Nombre, StringComparer.CurrentCultureIgnoreCase)
                .ToList(),
            Categorias = SportifyCategoryRules.AllCategories.ToList()
        };
    }

    public async Task<TrainingDto> CreateAsync(SaveTrainingDto dto, int? actingCoachId = null)
    {
        ClubDateRules.EnsureSchedule(dto.FechaHora, dto.FechaFin);
        var categoria = ValidateCategory(dto.Categoria);
        var sede = await RequireActiveSedeAsync(dto.SedeId);
        var entrenador = await RequireActiveCoachAsync(actingCoachId ?? dto.EntrenadorId);

        var entity = new Entrenamiento
        {
            SedeId = sede.Id,
            EntrenadorId = entrenador.Id,
            Categoria = categoria,
            Titulo = XssSanitizer.ValidateAndSanitize(dto.Titulo, nameof(dto.Titulo)),
            Descripcion = XssSanitizer.ValidateAndSanitizeOptional(dto.Descripcion, nameof(dto.Descripcion)) ?? string.Empty,
            FechaHora = dto.FechaHora,
            FechaFin = dto.FechaFin,
            CapacidadMaxima = dto.CapacidadMaxima > 0 ? dto.CapacidadMaxima : 20,
            Estado = "PENDIENTE",
            CreadoEn = ColombiaClock.Now
        };

        await _repository.AddAsync(entity);
        return MapToDto(entity, sede, entrenador);
    }

    public async Task<TrainingDto?> UpdateAsync(int id, SaveTrainingDto dto, int? actingCoachId = null)
    {
        var existing = await _repository.GetByIdActiveAsync(id);
        if (existing == null) return null;

        ClubDateRules.EnsureSchedule(dto.FechaHora, dto.FechaFin);
        var categoria = ValidateCategory(dto.Categoria);

        var nuevaSede = dto.SedeId != existing.SedeId
            ? await RequireActiveSedeAsync(dto.SedeId)
            : null;

        var nuevoEntrenador = actingCoachId is null && dto.EntrenadorId != existing.EntrenadorId
            ? await RequireActiveCoachAsync(dto.EntrenadorId)
            : null;

        existing.Titulo = XssSanitizer.ValidateAndSanitize(dto.Titulo, nameof(dto.Titulo));
        existing.Descripcion = XssSanitizer.ValidateAndSanitizeOptional(dto.Descripcion, nameof(dto.Descripcion)) ?? string.Empty;
        existing.FechaHora = dto.FechaHora;
        existing.FechaFin = dto.FechaFin;
        if (dto.CapacidadMaxima > 0)
            existing.CapacidadMaxima = dto.CapacidadMaxima;
        if (dto.Categoria is not null)
            existing.Categoria = categoria;
        if (nuevaSede != null) existing.SedeId = nuevaSede.Id;
        if (nuevoEntrenador != null) existing.EntrenadorId = nuevoEntrenador.Id;

        await _repository.UpdateAsync(existing);
        return MapToDto(existing, nuevaSede, nuevoEntrenador);
    }

    public async Task<bool> DeleteAsync(int id)
    {
        var existing = await _repository.GetByIdActiveAsync(id);
        if (existing == null) return false;

        existing.EliminadoEn = ColombiaClock.Now;
        await _repository.UpdateAsync(existing);
        return true;
    }

    public async Task<TrainingDto?> CloseTrainingAsync(int id)
    {
        var existing = await _repository.GetByIdActiveAsync(id);
        if (existing == null) return null;

        existing.Estado = "CERRADO";
        await _repository.UpdateAsync(existing);
        return MapToDto(existing);
    }

    public async Task<IEnumerable<TrainingAttendanceMemberDto>> GetAttendanceAsync(
        int id,
        string? categoriasFiltro = null,
        int? edadFiltro = null)
    {
        var asistencia = await _repository.GetAsistenciasByEntrenamientoIdAsync(id);
        var miembrosDb = await _repository.GetActiveMembersAsync();

        var requestedCats = ParseCategoryFilter(categoriasFiltro);

        var items = miembrosDb.Select(u =>
        {
            var registro = asistencia.FirstOrDefault(a => a.UsuarioId == u.Id);
            var modalidad = SportifyCategoryRules.ResolveModalityFromSede(u.SedeId, u.Sede?.Nombre);
            var categoria = SportifyCategoryRules.ResolveMemberCategory(u);
            var edad = SportifyCategoryRules.CalculateAge(u.FechaNacimiento);

            return new TrainingAttendanceMemberDto
            {
                Id = u.Id,
                Nombre = u.Nombre,
                Apellido = u.Apellido,
                Modalidad = modalidad,
                Categoria = categoria,
                Edad = edad,
                Asistio = registro != null && registro.Presente,
                Estado = registro?.Estado.ToString(),
                Observaciones = registro?.Observaciones
            };
        });

        if (requestedCats.Count > 0)
        {
            items = items.Where(m =>
                !string.IsNullOrWhiteSpace(m.Categoria) &&
                requestedCats.Contains(m.Categoria.ToUpperInvariant()));
        }

        if (edadFiltro.HasValue)
        {
            items = items.Where(m => m.Edad == edadFiltro.Value);
        }

        return items.ToList();
    }

    public async Task<byte[]?> GenerateAttendanceSheetPdfAsync(
        int id,
        string? categoriasFiltro = null,
        int? edadFiltro = null)
    {
        if (_pdfReportRenderer is null)
            return null;

        var training = await _repository.GetByIdActiveAsync(id);
        if (training is null)
            return null;

        var members = (await GetAttendanceAsync(id, categoriasFiltro, edadFiltro)).ToList();
        var trainingDto = MapToDto(training);

        return _pdfReportRenderer.RenderAttendanceSheet(trainingDto, members, categoriasFiltro);
    }

    public async Task<IEnumerable<MemberMonthlyAttendanceSummaryDto>> SearchMonthlyAttendanceAsync(
        int year,
        int month,
        string? search = null,
        string? categoria = null,
        int? usuarioId = null)
    {
        var miembros = await _repository.GetActiveMembersAsync();
        var asistenciasMes = await _repository.GetAsistenciasByMonthAsync(year, month);

        if (usuarioId.HasValue)
        {
            miembros = miembros.Where(m => m.Id == usuarioId.Value).ToList();
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            miembros = miembros.Where(m =>
                $"{m.Nombre} {m.Apellido}".Contains(term, StringComparison.OrdinalIgnoreCase) ||
                (m.NumeroDocumento != null && m.NumeroDocumento.Contains(term, StringComparison.OrdinalIgnoreCase))).ToList();
        }

        var requestedCats = ParseCategoryFilter(categoria);

        var summaries = miembros.Select(u =>
        {
            var modalidad = SportifyCategoryRules.ResolveModalityFromSede(u.SedeId, u.Sede?.Nombre);
            var cat = SportifyCategoryRules.ResolveMemberCategory(u);
            var edad = SportifyCategoryRules.CalculateAge(u.FechaNacimiento);
            var (numDoc, _) = SportifyCategoryRules.NormalizeOrGenerateProvisionalDocument(u.NumeroDocumento, u.Id);

            var registrosUsuario = asistenciasMes
                .Where(a => a.UsuarioId == u.Id)
                .OrderBy(a => a.Entrenamiento.FechaHora)
                .ToList();

            var totalPresente = registrosUsuario.Count(a => a.Estado == EstadoAsistencia.PRESENTE);
            var totalTarde = registrosUsuario.Count(a => a.Estado == EstadoAsistencia.TARDE);
            var totalAusente = registrosUsuario.Count(a => a.Estado == EstadoAsistencia.AUSENTE);
            var totalExcusa = registrosUsuario.Count(a => a.Estado == EstadoAsistencia.EXCUSA);

            return new MemberMonthlyAttendanceSummaryDto
            {
                UsuarioId = u.Id,
                NombreCompleto = NombreCompleto(u),
                TipoDocumento = string.IsNullOrWhiteSpace(u.TipoDocumento) ? "CC" : u.TipoDocumento,
                NumeroDocumento = numDoc,
                Modalidad = modalidad,
                Categoria = cat,
                Edad = edad,
                Anio = year,
                Mes = month,
                TotalAsistenciasEfectivas = totalPresente + totalTarde,
                TotalPresente = totalPresente,
                TotalTarde = totalTarde,
                TotalAusente = totalAusente,
                TotalExcusa = totalExcusa,
                Sesiones = registrosUsuario.Select(a => new MemberAttendanceSessionDetailDto
                {
                    EntrenamientoId = a.EntrenamientoId,
                    Titulo = a.Entrenamiento?.Titulo ?? string.Empty,
                    CategoriaEntrenamiento = a.Entrenamiento?.Categoria,
                    FechaHora = a.Entrenamiento?.FechaHora ?? a.FechaRegistro,
                    Estado = a.Estado.ToString(),
                    CuentaParaCobro = a.Estado is EstadoAsistencia.PRESENTE or EstadoAsistencia.TARDE,
                    Observaciones = a.Observaciones
                }).ToList()
            };
        });

        if (requestedCats.Count > 0)
        {
            summaries = summaries.Where(s =>
                !string.IsNullOrWhiteSpace(s.Categoria) &&
                requestedCats.Contains(s.Categoria.ToUpperInvariant()));
        }

        return summaries.OrderByDescending(s => s.TotalAsistenciasEfectivas).ThenBy(s => s.NombreCompleto).ToList();
    }

    /// <summary>
    /// Con la cuenta bloqueada: al corregir en seguida una marca, las dos peticiones intentaban crear el registro y la
    /// segunda fallaba por el índice único.
    /// </summary>
    public Task<(bool IsSuccess, string ErrorMessage)> MarkAttendanceAsync(
        int id,
        int usuarioId,
        EstadoAsistencia estado,
        string? observaciones) =>
        _accountLock.ForMemberAsync(usuarioId, () => MarkAttendanceLockedAsync(id, usuarioId, estado, observaciones));

    private async Task<(bool IsSuccess, string ErrorMessage)> MarkAttendanceLockedAsync(
        int id,
        int usuarioId,
        EstadoAsistencia estado,
        string? observaciones)
    {
        var training = await _repository.GetByIdAsync(id);
        if (training == null) return (false, "Entrenamiento no encontrado.");

        if (string.Equals(training.Estado, "CERRADO", StringComparison.OrdinalIgnoreCase))
            return (false, "El entrenamiento está cerrado y no admite cambios de asistencia.");

        if (!await _repository.IsActiveMemberAsync(usuarioId))
            return (false, "La asistencia solo se registra a deportistas activos.");

        var cleanObservaciones = XssSanitizer.ValidateAndSanitizeOptional(observaciones, nameof(observaciones));
        var asistioEfectivo = estado is EstadoAsistencia.PRESENTE or EstadoAsistencia.TARDE;
        var existingAttendance = await _repository.GetAsistenciaAsync(id, usuarioId);

        if (existingAttendance != null)
        {
            existingAttendance.Estado = estado;
            existingAttendance.Presente = asistioEfectivo;
            existingAttendance.Observaciones = cleanObservaciones;
            existingAttendance.FechaRegistro = ColombiaClock.Now;
            await _repository.SaveChangesAsync();
        }
        else
        {
            var asistencia = new Asistencia
            {
                EntrenamientoId = id,
                UsuarioId = usuarioId,
                Estado = estado,
                Presente = asistioEfectivo,
                Observaciones = cleanObservaciones,
                FechaRegistro = ColombiaClock.Now
            };
            await _repository.AddAsistenciaAsync(asistencia);
        }

        return (true, string.Empty);
    }

    /// <summary>Nula cuando la sesión es para todas las categorías.</summary>
    private static string? ValidateCategory(string? categoria)
    {
        if (string.IsNullOrWhiteSpace(categoria))
            return null;

        var normalizada = categoria.Trim().ToUpperInvariant();
        if (!SportifyCategoryRules.AllCategories.Contains(normalizada))
            throw new ArgumentException($"La categoría '{categoria}' no existe.");

        return normalizada;
    }

    private static HashSet<string> ParseCategoryFilter(string? rawCategories)
    {
        if (string.IsNullOrWhiteSpace(rawCategories))
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        return rawCategories
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(c => c.ToUpperInvariant())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private async Task<Sede> RequireActiveSedeAsync(int sedeId)
    {
        var sede = sedeId > 0 ? await _repository.GetSedeByIdAsync(sedeId) : null;
        if (sede is null || !sede.Activo)
            throw new ArgumentException("Selecciona una sede activa para el entrenamiento.");

        return sede;
    }

    private async Task<Usuario> RequireActiveCoachAsync(int usuarioId)
    {
        var entrenador = usuarioId > 0 ? await _repository.GetActiveCoachByIdAsync(usuarioId) : null;
        if (entrenador is null)
            throw new ArgumentException("Selecciona un entrenador activo como responsable del entrenamiento.");

        return entrenador;
    }

    private static string NombreCompleto(Usuario u) => $"{u.Nombre} {u.Apellido}".Trim();

    private static TrainingDto MapToDto(Entrenamiento e, Sede? sede = null, Usuario? entrenador = null)
    {
        var responsable = entrenador ?? e.Entrenador;

        return new TrainingDto
        {
            Id = e.Id,
            SedeId = e.SedeId,
            SedeNombre = (sede ?? e.Sede)?.Nombre,
            EntrenadorId = e.EntrenadorId,
            EntrenadorNombre = responsable is null ? null : NombreCompleto(responsable),
            Categoria = e.Categoria,
            Titulo = e.Titulo,
            Descripcion = e.Descripcion,
            FechaHora = e.FechaHora,
            FechaFin = e.FechaFin,
            CapacidadMaxima = e.CapacidadMaxima,
            Estado = e.Estado,
            CreadoEn = e.CreadoEn
        };
    }
}
