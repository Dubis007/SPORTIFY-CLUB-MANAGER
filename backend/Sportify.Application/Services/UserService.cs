using Sportify.Application.DTOs.Users;
using Sportify.Application.Interfaces;
using Sportify.Application.Security;
using Sportify.Domain.Entities;
using Sportify.Domain.Rules;
using Sportify.Domain.Time;

namespace Sportify.Application.Services;

/// <summary>Implementación del servicio CRUD de usuarios, modalidades (ESCUELA/CLUB), categorías y documentos CC/TI.</summary>
public class UserService : IUserService
{
    private const string MemberRole = "MIEMBRO";
    private const string AdminRole = "ADMIN";

    private readonly IUserRepository _userRepository;
    private readonly IFileStorageService? _fileStorageService;
    private readonly IMemberAccountLock _accountLock;

    public UserService(
        IUserRepository userRepository,
        IFileStorageService? fileStorageService = null,
        IMemberAccountLock? accountLock = null)
    {
        _userRepository = userRepository;
        _fileStorageService = fileStorageService;
        _accountLock = accountLock ?? NoMemberAccountLock.Instance;
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<UserDto>> GetAllAsync(
        string? modalidad = null,
        string? categoria = null,
        int? edad = null,
        bool soloMiembros = false)
    {
        var usuarios = await _userRepository.GetAllAsync();
        var dtos = usuarios.Select(MapToDto);

        if (soloMiembros)
        {
            dtos = dtos.Where(u => u.Roles.Contains(MemberRole, StringComparer.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(modalidad))
        {
            var normModalidad = modalidad.Trim().ToUpperInvariant();
            dtos = dtos.Where(u => string.Equals(u.Modalidad, normModalidad, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(categoria))
        {
            var normCat = categoria.Trim().ToUpperInvariant();
            dtos = dtos.Where(u => string.Equals(u.Categoria, normCat, StringComparison.OrdinalIgnoreCase));
        }

        if (edad.HasValue)
        {
            dtos = dtos.Where(u => u.Edad == edad.Value);
        }

        return dtos.ToList();
    }

    /// <inheritdoc/>
    public async Task<UserDto?> GetByIdAsync(int id)
    {
        var usuario = await _userRepository.GetByIdAsync(id);
        return usuario is null ? null : MapToDto(usuario);
    }

    /// <inheritdoc/>
    public Task<UserDto> CreateAsync(CreateUserDto dto) =>
        _accountLock.ForAccountsAsync(() => CreateLockedAsync(dto));

    private async Task<UserDto> CreateLockedAsync(CreateUserDto dto)
    {
        var rol = RequireRole(dto.RolNombre);
        var existe = await _userRepository.GetByEmailAsync(dto.Correo);
        if (existe is not null)
            throw new InvalidOperationException($"El correo '{dto.Correo}' ya está registrado");

        var nombre = XssSanitizer.ValidateAndSanitize(dto.Nombre, nameof(dto.Nombre));
        var apellido = XssSanitizer.ValidateAndSanitize(dto.Apellido, nameof(dto.Apellido));
        var correo = XssSanitizer.ValidateAndSanitize(dto.Correo, nameof(dto.Correo));
        var tipoDocumento = SportifyCategoryRules.ValidateDocumentType(dto.TipoDocumento);
        var (numeroDocumento, esProvisional) = SportifyCategoryRules.NormalizeDocumentForWrite(dto.NumeroDocumento);
        await _userRepository.EnsureDocumentIsFreeAsync(numeroDocumento);
        var preferenciaTema = SportifyCategoryRules.NormalizeThemePreference(dto.PreferenciaTema);
        var fechaNacimiento = SportifyCategoryRules.ValidateBirthDate(dto.FechaNacimiento);

        // Una sede inexistente terminaba en un 500 al guardar por la clave foránea
        var sedeElegida = dto.SedeId.HasValue ? await RequireSedeAsync(dto.SedeId.Value) : null;
        var modalidad = sedeElegida is not null
            ? SportifyCategoryRules.ResolveModalityFromSede(sedeElegida.Id, sedeElegida.Nombre, sedeElegida.CodigoOficial)
            : SportifyCategoryRules.ModalidadEscuela;
        // La categoría es de los deportistas: una cuenta del personal no lleva
        var esDeportista = rol == MemberRole;
        var categoria = esDeportista
            ? SportifyCategoryRules.ValidateAndResolveCategory(modalidad, dto.Categoria, fechaNacimiento)
            : null;
        var asignadaManualmente = esDeportista && !string.IsNullOrWhiteSpace(dto.Categoria);

        var usuario = new Usuario
        {
            Nombre = nombre,
            Apellido = apellido,
            Correo = correo,
            ContrasenaHash = BCrypt.Net.BCrypt.HashPassword(dto.Contrasena),
            TipoDocumento = tipoDocumento,
            NumeroDocumento = numeroDocumento,
            RequiereActualizarDocumento = esProvisional,
            SedeId = dto.SedeId,
            Categoria = categoria,
            CategoriaAsignadaManualmente = asignadaManualmente,
            PreferenciaTema = preferenciaTema,
            FechaNacimiento = fechaNacimiento,
            Activo = true,
            CreadoEn = ColombiaClock.Now,
            ActualizadoEn = ColombiaClock.Now
        };

        await _userRepository.CreateAsync(usuario, rol);
        var reloaded = await _userRepository.GetByIdAsync(usuario.Id) ?? usuario;

        return MapToDto(reloaded);
    }

    /// <inheritdoc/>
    public Task<UserDto> UpdateAsync(int id, UpdateUserDto dto) =>
        _accountLock.ForAccountsAsync(() => UpdateLockedAsync(id, dto));

    private async Task<UserDto> UpdateLockedAsync(int id, UpdateUserDto dto)
    {
        var rol = string.IsNullOrWhiteSpace(dto.RolNombre) ? null : RequireRole(dto.RolNombre);
        var usuario = await _userRepository.GetByIdAsync(id)
            ?? throw new KeyNotFoundException($"Usuario con Id={id} no encontrado");

        if (rol is not null && rol != AdminRole)
            await EnsureNotLastAdminAsync(usuario);

        if (!string.Equals(usuario.Correo, dto.Correo, StringComparison.OrdinalIgnoreCase))
        {
            var duplicado = await _userRepository.GetByEmailAsync(dto.Correo);
            if (duplicado is not null)
                throw new InvalidOperationException($"El correo '{dto.Correo}' ya está registrado por otro usuario");
        }

        usuario.Nombre = XssSanitizer.ValidateAndSanitize(dto.Nombre, nameof(dto.Nombre));
        usuario.Apellido = XssSanitizer.ValidateAndSanitize(dto.Apellido, nameof(dto.Apellido));
        usuario.Correo = XssSanitizer.ValidateAndSanitize(dto.Correo, nameof(dto.Correo));

        if (!string.IsNullOrWhiteSpace(dto.TipoDocumento))
        {
            usuario.TipoDocumento = SportifyCategoryRules.ValidateDocumentType(dto.TipoDocumento);
        }

        // Solo se valida un número nuevo: el formulario reenvía el actual y un valor antiguo no debe impedir otros cambios
        if (!string.IsNullOrWhiteSpace(dto.NumeroDocumento)
            && !string.Equals(dto.NumeroDocumento.Trim(), usuario.NumeroDocumento, StringComparison.OrdinalIgnoreCase))
        {
            var (numDoc, esProv) = SportifyCategoryRules.NormalizeDocumentForWrite(dto.NumeroDocumento);
            await _userRepository.EnsureDocumentIsFreeAsync(numDoc, id);
            usuario.NumeroDocumento = numDoc;
            usuario.RequiereActualizarDocumento = esProv;
        }

        if (!string.IsNullOrWhiteSpace(dto.PreferenciaTema))
        {
            usuario.PreferenciaTema = SportifyCategoryRules.NormalizeThemePreference(dto.PreferenciaTema);
        }

        var modalidadAnterior = SportifyCategoryRules.ResolveModalityFromSede(usuario.SedeId, usuario.Sede?.Nombre, usuario.Sede?.CodigoOficial);
        if (dto.SedeId.HasValue && dto.SedeId != usuario.SedeId)
        {
            // La sede nueva se valida y se cuelga completa: la modalidad se calcula con su nombre, no con el de la anterior
            var nuevaSede = await RequireSedeAsync(dto.SedeId.Value);
            usuario.SedeId = nuevaSede.Id;
            usuario.Sede = nuevaSede;
        }

        // Igual que el documento: solo se valida una fecha nueva
        if (dto.FechaNacimiento is { } fecha && fecha.Date != usuario.FechaNacimiento?.Date)
            usuario.FechaNacimiento = SportifyCategoryRules.ValidateBirthDate(fecha);

        var modalidad = SportifyCategoryRules.ResolveModalityFromSede(usuario.SedeId, usuario.Sede?.Nombre, usuario.Sede?.CodigoOficial);
        if (rol is null ? IsStaff(usuario) : rol != MemberRole)
        {
            usuario.Categoria = null;
            usuario.CategoriaAsignadaManualmente = false;
        }
        else if (!string.IsNullOrWhiteSpace(dto.Categoria))
        {
            usuario.Categoria = SportifyCategoryRules.ValidateAndResolveCategory(modalidad, dto.Categoria, usuario.FechaNacimiento);
            usuario.CategoriaAsignadaManualmente = true;
        }
        else if (dto.Categoria is not null // Vacía: automática
            || modalidad != modalidadAnterior // La de la otra modalidad ya no sirve
            || (!usuario.CategoriaAsignadaManualmente && modalidad == SportifyCategoryRules.ModalidadClub))
        {
            usuario.Categoria = SportifyCategoryRules.ValidateAndResolveCategory(modalidad, null, usuario.FechaNacimiento);
            usuario.CategoriaAsignadaManualmente = false;
        }

        usuario.ActualizadoEn = ColombiaClock.Now;

        await _userRepository.UpdateAsync(usuario);

        if (rol is not null)
        {
            await _userRepository.UpdateRoleAsync(usuario.Id, rol);
        }

        usuario = await _userRepository.GetByIdAsync(usuario.Id) ?? usuario;

        return MapToDto(usuario);
    }

    /// <inheritdoc/>
    public async Task<UserDto> PromoteToClubAsync(int id, string? categoriaClub = null)
    {
        var usuario = await _userRepository.GetByIdAsync(id)
            ?? throw new KeyNotFoundException($"Usuario con Id={id} no encontrado");

        EnsureIsAthlete(usuario);

        // Se asigna la sede CLUB que ya existe en el club actual (o fallback por Id=2 en mocks unitarios heredados).
        var sedeClub = await _userRepository.GetOfficialSedeByCodeAsync(SportifyCategoryRules.ModalidadClub)
            ?? await _userRepository.GetSedeByIdAsync(SportifyCategoryRules.ClubSedeId)
            ?? throw new InvalidOperationException("No existe la sede oficial CLUB en este club para promover al deportista.");

        usuario.SedeId = sedeClub.Id;
        usuario.Sede = sedeClub;
        usuario.Categoria = SportifyCategoryRules.ValidateAndResolveCategory(
            SportifyCategoryRules.ModalidadClub,
            categoriaClub,
            usuario.FechaNacimiento);
        usuario.CategoriaAsignadaManualmente = !string.IsNullOrWhiteSpace(categoriaClub);
        usuario.ActualizadoEn = ColombiaClock.Now;

        await _userRepository.UpdateAsync(usuario);
        return MapToDto(usuario);
    }

    /// <inheritdoc/>
    public async Task<UserDto> AssignCategoryAsync(int id, AssignCategoryDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Categoria))
            throw new ArgumentException("Debe especificar la categoría a asignar.", nameof(dto.Categoria));

        var usuario = await _userRepository.GetByIdAsync(id)
            ?? throw new KeyNotFoundException($"Usuario con Id={id} no encontrado");

        EnsureIsAthlete(usuario);

        var normCat = dto.Categoria.Trim().ToUpperInvariant();
        string modalidadCategoria;
        if (SportifyCategoryRules.ClubCategories.Contains(normCat))
            modalidadCategoria = SportifyCategoryRules.ModalidadClub;
        else if (SportifyCategoryRules.EscuelaCategories.Contains(normCat))
            modalidadCategoria = SportifyCategoryRules.ModalidadEscuela;
        else
            throw new ArgumentException($"La categoría '{dto.Categoria}' no es válida.");

        if (dto.SedeId.HasValue)
        {
            // Antes un id de sede inexistente terminaba en un 500 por la clave foránea
            var sede = await RequireSedeAsync(dto.SedeId.Value, usuario.SedeId);
            var modalidadSede = SportifyCategoryRules.ResolveModalityFromSede(sede.Id, sede.Nombre, sede.CodigoOficial);
            if (modalidadSede != modalidadCategoria)
            {
                throw new ArgumentException(
                    $"La categoría '{normCat}' es de {modalidadCategoria} y la sede '{sede.Nombre}' es de {modalidadSede}.");
            }

            usuario.SedeId = sede.Id;
            usuario.Sede = sede;
        }
        else if (usuario.SedeId is null)
        {
            var sedeOficial = await _userRepository.GetOfficialSedeByCodeAsync(modalidadCategoria);
            if (sedeOficial is not null)
            {
                usuario.SedeId = sedeOficial.Id;
                usuario.Sede = sedeOficial;
            }
            else
            {
                usuario.SedeId = modalidadCategoria == SportifyCategoryRules.ModalidadClub
                    ? SportifyCategoryRules.ClubSedeId
                    : SportifyCategoryRules.EscuelaSedeId;
            }
        }
        else
        {
            var modalidadActual = SportifyCategoryRules.ResolveModalityFromSede(usuario.SedeId, usuario.Sede?.Nombre, usuario.Sede?.CodigoOficial);
            if (modalidadActual != modalidadCategoria)
            {
                throw new ArgumentException(
                    $"La categoría '{normCat}' es de {modalidadCategoria} y el deportista está en {modalidadActual}. " +
                    $"Elija la modalidad {modalidadCategoria} o use la promoción a CLUB.");
            }
        }

        usuario.Categoria = normCat;
        usuario.CategoriaAsignadaManualmente = true;
        usuario.ActualizadoEn = ColombiaClock.Now;

        await _userRepository.UpdateAsync(usuario);
        return MapToDto(usuario);
    }

    /// <inheritdoc/>
    public async Task DeleteAsync(int id)
    {
        var rutas = await _accountLock.ForAccountsAsync(() => DeleteLockedAsync(id));

        // Los archivos se borran cuando la base ya confirmó: si el borrado se deshace, siguen ahí
        StoredFileCleanup.DeleteStoredFiles(_fileStorageService, rutas);
    }

    private async Task<IReadOnlyList<string>> DeleteLockedAsync(int id)
    {
        var usuario = await _userRepository.GetByIdAsync(id)
            ?? throw new KeyNotFoundException($"Usuario con Id={id} no encontrado");

        await EnsureNotLastAdminAsync(usuario);

        // Esas claves foráneas no borran en cascada: antes la base rechazaba el DELETE y el API respondía 500
        var (pagosAprobados, entrenamientos, evaluaciones) = await _userRepository.CountStaffHistoryAsync(id);
        var historial = new List<string>();
        if (pagosAprobados > 0) historial.Add($"{pagosAprobados} pago(s) aprobados por él");
        if (entrenamientos > 0) historial.Add($"{entrenamientos} entrenamiento(s) que dirige");
        if (evaluaciones > 0) historial.Add($"{evaluaciones} evaluación(es) que registró");
        if (historial.Count > 0)
        {
            throw new InvalidOperationException(
                $"No se puede borrar el usuario porque tiene {string.Join(", ", historial)}. " +
                "Desactívelo para quitarle el acceso y conservar el historial.");
        }

        return await _userRepository.DeleteAsync(id) ?? [];
    }

    /// <inheritdoc/>
    public Task SetStatusAsync(int id, bool activo) =>
        _accountLock.ForAccountsAsync(() => SetStatusLockedAsync(id, activo));

    private async Task<bool> SetStatusLockedAsync(int id, bool activo)
    {
        var usuario = await _userRepository.GetByIdAsync(id)
            ?? throw new KeyNotFoundException($"Usuario con Id={id} no encontrado");

        if (!activo)
            await EnsureNotLastAdminAsync(usuario);

        usuario.Activo = activo;
        usuario.ActualizadoEn = ColombiaClock.Now;
        await _userRepository.UpdateAsync(usuario);
        return activo;
    }

    public async Task ResetPasswordAsync(int id, string defaultPassword)
    {
        var user = await _userRepository.GetByIdAsync(id);
        if (user == null) throw new KeyNotFoundException("Usuario no encontrado");

        user.ContrasenaHash = BCrypt.Net.BCrypt.HashPassword(defaultPassword);
        user.SolicitaCambioClave = false;
        user.IntentosFallidos = 0;
        user.BloqueadoHasta = null;
        user.ActualizadoEn = ColombiaClock.Now;

        await _userRepository.UpdateAsync(user);
    }

    public async Task<IEnumerable<UpcomingBirthdayDto>> GetUpcomingBirthdaysAsync(
        int withinDays = 366,
        DateTime? referenceDate = null)
    {
        var maxWindow = Math.Clamp(withinDays, 0, 366);
        var today = (referenceDate ?? ColombiaClock.Today).Date;
        var usuarios = await _userRepository.GetAllAsync();

        static DateTime BuildBirthdayInYear(int year, int month, int day)
        {
            var safeDay = Math.Min(day, DateTime.DaysInMonth(year, month));
            return new DateTime(year, month, safeDay, 0, 0, 0, DateTimeKind.Utc);
        }

        return usuarios
            .Where(u => u.Activo && u.FechaNacimiento.HasValue)
            .Select(u =>
            {
                var birth = u.FechaNacimiento!.Value;
                var nextDate = BuildBirthdayInYear(today.Year, birth.Month, birth.Day);
                if (nextDate < today)
                {
                    nextDate = BuildBirthdayInYear(today.Year + 1, birth.Month, birth.Day);
                }

                var diasFaltantes = (int)(nextDate - today).TotalDays;
                var primaryRole = u.UsuarioRoles?
                    .Select(ur => ur.Rol?.Nombre)
                    .FirstOrDefault(r => !string.IsNullOrWhiteSpace(r)) ?? "MIEMBRO";

                return new UpcomingBirthdayDto
                {
                    UsuarioId = u.Id,
                    NombreCompleto = $"{u.Nombre} {u.Apellido}".Trim(),
                    Rol = primaryRole!,
                    Mes = birth.Month,
                    Dia = birth.Day,
                    ProximaFecha = nextDate,
                    DiasFaltantes = diasFaltantes
                };
            })
            .Where(b => b.DiasFaltantes <= maxWindow)
            .OrderBy(b => b.DiasFaltantes)
            .ThenBy(b => b.NombreCompleto)
            .ToList();
    }

    private static readonly string[] StaffRoles = [AdminRole, "CONTADOR", "ENTRENADOR"];

    /// <summary>Antes un rol que no existe se ignoraba y la cuenta quedaba creada sin ningún rol.</summary>
    private static string RequireRole(string rolNombre)
    {
        var rol = rolNombre.Trim().ToUpperInvariant();
        if (rol != MemberRole && !StaffRoles.Contains(rol))
        {
            throw new ArgumentException(
                $"El rol '{rolNombre}' no existe. Roles válidos: {string.Join(", ", StaffRoles)}, {MemberRole}.");
        }

        return rol;
    }

    private static bool IsStaff(Usuario usuario) => StaffRoles.Any(rol => HasRole(usuario, rol));

    private static bool HasRole(Usuario usuario, string rol) =>
        usuario.UsuarioRoles?.Any(ur => string.Equals(ur.Rol?.Nombre, rol, StringComparison.OrdinalIgnoreCase)) == true;

    /// <summary>
    /// Sin un administrador activo nadie puede crear cuentas ni restablecer contraseñas. Antes el único podía
    /// desactivarse, borrarse o cambiarse de rol, y para recuperar el acceso había que tocar la base.
    /// </summary>
    private async Task EnsureNotLastAdminAsync(Usuario usuario)
    {
        if (usuario.Activo
            && HasRole(usuario, AdminRole)
            && !await _userRepository.HasOtherActiveAdminAsync(usuario.Id))
        {
            throw new InvalidOperationException(
                "Es el único administrador activo del club. Cree o active otro antes de quitarle el acceso.");
        }
    }

    /// <summary>
    /// Modalidad y categoría son datos deportivos: el ENTRENADOR podía cambiárselos al ADMIN o al CONTADOR
    /// con PATCH /api/users/{id}/category. Solo se aceptan usuarios sin rol de personal.
    /// </summary>
    private static void EnsureIsAthlete(Usuario usuario)
    {
        if (IsStaff(usuario))
        {
            throw new InvalidOperationException(
                "La modalidad y la categoría deportiva solo se asignan a deportistas (rol MIEMBRO).");
        }
    }

    /// <summary>Quien ya está en una sede inactiva la conserva; una nueva tiene que estar activa.</summary>
    private async Task<Sede> RequireSedeAsync(int sedeId, int? sedeActualId = null)
    {
        var sede = await _userRepository.GetSedeByIdAsync(sedeId)
            ?? throw new ArgumentException($"La sede con Id={sedeId} no existe.");

        if (!sede.Activo && sede.Id != sedeActualId)
            throw new ArgumentException($"La sede '{sede.Nombre}' está inactiva. Elige una sede activa.");

        return sede;
    }

    private static UserDto MapToDto(Usuario u)
    {
        var modalidad = SportifyCategoryRules.ResolveModalityFromSede(u.SedeId, u.Sede?.Nombre, u.Sede?.CodigoOficial);
        var edad = SportifyCategoryRules.CalculateAge(u.FechaNacimiento);
        var categoria = IsStaff(u)
            ? null
            : !string.IsNullOrWhiteSpace(u.Categoria)
                ? u.Categoria
                : SportifyCategoryRules.ValidateAndResolveCategory(modalidad, null, u.FechaNacimiento);

        var (numDoc, esProv) = SportifyCategoryRules.NormalizeOrGenerateProvisionalDocument(u.NumeroDocumento, u.Id);

        return new UserDto
        {
            Id = u.Id,
            Nombre = u.Nombre,
            Apellido = u.Apellido,
            Correo = u.Correo,
            TipoDocumento = string.IsNullOrWhiteSpace(u.TipoDocumento) ? "CC" : u.TipoDocumento,
            NumeroDocumento = numDoc,
            RequiereActualizarDocumento = u.RequiereActualizarDocumento || esProv,
            Activo = u.Activo,
            SolicitaCambioClave = u.SolicitaCambioClave,
            SedeId = u.SedeId,
            SedeNombre = u.Sede?.Nombre ?? modalidad,
            Modalidad = modalidad,
            Categoria = categoria,
            CategoriaAsignadaManualmente = u.CategoriaAsignadaManualmente,
            Edad = edad,
            PreferenciaTema = SportifyCategoryRules.StoredThemePreferenceOrSystem(u.PreferenciaTema),
            AutorizadoEntrenarEnMora = u.AutorizadoEntrenarEnMora,
            TieneFotoCarnet = !string.IsNullOrWhiteSpace(u.FotoCarnetRuta),
            FechaNacimiento = u.FechaNacimiento,
            CreadoEn = u.CreadoEn,
            Roles = u.UsuarioRoles?
                .Select(ur => ur.Rol?.Nombre ?? string.Empty)
                .Where(r => !string.IsNullOrEmpty(r))
                .ToList() ?? new List<string>()
        };
    }
}
