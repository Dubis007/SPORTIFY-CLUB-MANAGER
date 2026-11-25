using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.IdentityModel.Tokens;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

using Sportify.Application;
using Sportify.Infrastructure;
using Sportify.Api.Middlewares;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);
builder.Configuration.AddEnvironmentVariables();

// Secretos: el código no trae llaves por defecto. Fuera de Development la API no arranca si falta alguna
// o si se dejó un valor de ejemplo; en Development usa las de appsettings.Development.json.
var isDevelopment = builder.Environment.IsDevelopment();
var jwtSecret = Sportify.Infrastructure.Security.SecretConfigurationValidator.ResolveJwtSecret(builder.Configuration, isDevelopment);
var encryptionMasterKey = Sportify.Infrastructure.Security.SecretConfigurationValidator.ResolveEncryptionMasterKey(builder.Configuration, isDevelopment);

// Los comprobantes se guardan fuera de wwwroot y solo se entregan por GET /api/receipts/{id}/preview, que exige sesión.
// La carpeta se crea al arrancar para que un despliegue limpio no falle en la primera subida.
Directory.CreateDirectory(Path.Combine(
    Sportify.Infrastructure.Storage.FileStorageService.ResolveBasePath(builder.Configuration), "receipts"));

// --- ESCALABILIDAD Y RENDIMIENTO ---

// 1. Response Compression (Brotli y Gzip)
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
});

// 2. Health Checks + HttpClient para comunicación interservicios (MS1 :5101 y MS2 :5102)
builder.Services.AddHttpClient();
builder.Services.AddHealthChecks()
    .AddDbContextCheck<Sportify.Infrastructure.Persistence.SportifyDbContext>("Database");

// --- SEGURIDAD Y HARDENING ---

// 3. Global Exception Handler moderno
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// 4. Rate Limiting (Proteccion contra fuerza bruta)
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // Cupo por dirección IP: con una sola ventana compartida, quien lanzara 30 intentos fallidos en un minuto
    // dejaba sin poder iniciar sesión a todo el club durante esa ventana.
    options.AddPolicy("AuthRateLimit", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "sin-ip",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 30,
                Window = TimeSpan.FromMinutes(1),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 2
            }));

    // Renovar la sesión o su token anti-CSRF: cupo por usuario, porque todo el club puede salir por la misma dirección IP
    options.AddPolicy("SessionRateLimit", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                ?? httpContext.Connection.RemoteIpAddress?.ToString() ?? "sin-ip",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 30,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    // Verificación pública del carnet (sin sesión): cupo por dirección IP para frenar el barrido de tokens
    // y la descarga masiva de fotografías. Un comercio que escanea carnets no se acerca a este límite.
    options.AddPolicy("PublicCarnetRateLimit", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "sin-ip",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 60,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

// Configurar base de datos y servicios (DbContext Pooling ya configurado en AddInfrastructure)
builder.Services.AddInfrastructure(builder.Configuration, encryptionMasterKey);
QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
builder.Services.AddApplication();

builder.Services.AddControllers(options =>
    {
        options.Filters.Add<Sportify.Api.Filters.XssInputValidationFilter>();
        options.ModelBinderProviders.Insert(0, new Sportify.Api.ModelBinding.InvariantDecimalModelBinderProvider());
    })
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter());
    });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddOpenApi();

var key = Encoding.UTF8.GetBytes(jwtSecret);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["JwtSettings:Issuer"],
            ValidAudience = builder.Configuration["JwtSettings:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(key),
            // Por defecto son 5 minutos: un token de 60 seguía sirviendo hasta el 65
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });

builder.Services.AddAuthorization();

// 5. CORS estricto: admite el Frontend (Vite), Docker/Render y llamadas interservicios (MS1 :5101 y MS2 :5102)
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? [
        "http://localhost:5173",
        "https://localhost:5173",
        "http://localhost:5101",
        "http://localhost:5102"
    ];

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend",
        policy => policy
            .WithOrigins(allowedOrigins)
            .AllowAnyMethod()
            .AllowAnyHeader().WithExposedHeaders("X-CSRF-TOKEN")
            .AllowCredentials());
});

var app = builder.Build();

if (isDevelopment
    && (Sportify.Infrastructure.Security.SecretConfigurationValidator.IsPubliclyKnownSecret(jwtSecret)
        || Sportify.Infrastructure.Security.SecretConfigurationValidator.IsPubliclyKnownSecret(encryptionMasterKey)))
{
    app.Logger.LogWarning(
        "Sportify usa las llaves de desarrollo incluidas en el repositorio (JWT y cifrado). " +
        "Sirven solo para trabajar en local: no expongas esta instancia a Internet.");
}

// Seeders y Migraciones
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        var context = services.GetRequiredService<Sportify.Infrastructure.Persistence.SportifyDbContext>();

        try
        {
            var connStr = context.Database.GetDbConnection().ConnectionString;
            var builder2 = new System.Data.Common.DbConnectionStringBuilder { ConnectionString = connStr };
            builder2["Database"] = "";
            using var connection = new MySql.Data.MySqlClient.MySqlConnection(builder2.ConnectionString);
            connection.Open();
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "CREATE DATABASE IF NOT EXISTS sportify_db;";
            cmd.ExecuteNonQuery();
        }
        catch { }

        try
        {
            context.Database.Migrate();
        }
        catch
        {
            context.Database.EnsureCreated();
        }

        // Guardas idempotentes de evolución de esquema para bases MySQL existentes
        try
        {
            using var schemaConn = new MySql.Data.MySqlClient.MySqlConnection(context.Database.GetDbConnection().ConnectionString);
            schemaConn.Open();

            static bool ColumnExists(MySql.Data.MySqlClient.MySqlConnection conn, string table, string column)
            {
                using var checkCmd = conn.CreateCommand();
                checkCmd.CommandText = @"
                    SELECT COUNT(*)
                    FROM INFORMATION_SCHEMA.COLUMNS
                    WHERE TABLE_SCHEMA = DATABASE()
                      AND TABLE_NAME = @table
                      AND COLUMN_NAME = @column;";
                checkCmd.Parameters.AddWithValue("@table", table);
                checkCmd.Parameters.AddWithValue("@column", column);
                return Convert.ToInt32(checkCmd.ExecuteScalar()) > 0;
            }

            if (!ColumnExists(schemaConn, "Asistencias", "Estado"))
            {
                using var alterCmd = schemaConn.CreateCommand();
                alterCmd.CommandText = @"
                    ALTER TABLE Asistencias ADD COLUMN Estado VARCHAR(20) NOT NULL DEFAULT 'PRESENTE';
                    UPDATE Asistencias SET Estado = CASE WHEN Presente = 1 THEN 'PRESENTE' ELSE 'AUSENTE' END;";
                alterCmd.ExecuteNonQuery();
            }

            if (!ColumnExists(schemaConn, "Usuarios", "FechaNacimiento"))
            {
                using var alterUsersCmd = schemaConn.CreateCommand();
                alterUsersCmd.CommandText = "ALTER TABLE Usuarios ADD COLUMN FechaNacimiento DATETIME NULL;";
                alterUsersCmd.ExecuteNonQuery();
            }

            if (!ColumnExists(schemaConn, "Usuarios", "IntentosFallidos"))
            {
                using var alterFailedCmd = schemaConn.CreateCommand();
                alterFailedCmd.CommandText = "ALTER TABLE Usuarios ADD COLUMN IntentosFallidos INT NOT NULL DEFAULT 0;";
                alterFailedCmd.ExecuteNonQuery();
            }

            if (!ColumnExists(schemaConn, "Usuarios", "BloqueadoHasta"))
            {
                using var alterLockCmd = schemaConn.CreateCommand();
                alterLockCmd.CommandText = "ALTER TABLE Usuarios ADD COLUMN BloqueadoHasta DATETIME NULL;";
                alterLockCmd.ExecuteNonQuery();
            }

            // Devuelve true si la columna no existía y se acaba de crear
            static bool EnsureColumn(MySql.Data.MySqlClient.MySqlConnection conn, string table, string column, string definition)
            {
                if (ColumnExists(conn, table, column))
                    return false;

                using var cmd = conn.CreateCommand();
                cmd.CommandText = $"ALTER TABLE {table} ADD COLUMN {column} {definition};";
                cmd.ExecuteNonQuery();
                return true;
            }

            EnsureColumn(schemaConn, "Usuarios", "TipoDocumento", "VARCHAR(10) NOT NULL DEFAULT 'CC'");
            EnsureColumn(schemaConn, "Usuarios", "NumeroDocumento", "VARCHAR(50) NOT NULL DEFAULT ''");
            EnsureColumn(schemaConn, "Usuarios", "RequiereActualizarDocumento", "TINYINT(1) NOT NULL DEFAULT 1");
            EnsureColumn(schemaConn, "Usuarios", "Categoria", "VARCHAR(50) NULL");
            EnsureColumn(schemaConn, "Usuarios", "CategoriaAsignadaManualmente", "TINYINT(1) NOT NULL DEFAULT 0");
            // Solo crea la columna donde falta: las cuentas existentes conservan el "light" o "dark" que ya tenían
            EnsureColumn(schemaConn, "Usuarios", "PreferenciaTema", "VARCHAR(20) NOT NULL DEFAULT 'system'");
            EnsureColumn(schemaConn, "Usuarios", "AutorizadoEntrenarEnMora", "TINYINT(1) NOT NULL DEFAULT 0");
            EnsureColumn(schemaConn, "Usuarios", "FotoCarnetRuta", "VARCHAR(500) NULL");
            EnsureColumn(schemaConn, "Usuarios", "CarnetQrToken", "VARCHAR(100) NULL");
            EnsureColumn(schemaConn, "Entrenamientos", "Categoria", "VARCHAR(50) NULL");
            EnsureColumn(schemaConn, "Competencias", "CostoInscripcionCOP", "DECIMAL(18,2) NOT NULL DEFAULT 50000");
            EnsureColumn(schemaConn, "Pagos", "TipoPago", "VARCHAR(30) NOT NULL DEFAULT 'MENSUALIDAD_TOTAL'");
            EnsureColumn(schemaConn, "Pagos", "CompetenciaId", "INT NULL");
            EnsureColumn(schemaConn, "Pagos", "DescripcionConcepto", "VARCHAR(500) NULL");
            EnsureColumn(schemaConn, "EvaluacionesCompetencia", "ObservacionPredeterminadaId", "INT NULL");
            EnsureColumn(schemaConn, "EvaluacionesCompetencia", "TipoObservacion", "VARCHAR(30) NOT NULL DEFAULT 'PROPIA'");

            // Mora de las membresías: la cancelación congela la deuda y los abonos se acumulan en la cuota más antigua
            if (EnsureColumn(schemaConn, "Membresias", "FechaCancelacion", "DATETIME NULL"))
            {
                using var cancelBackfillCmd = schemaConn.CreateCommand();
                cancelBackfillCmd.CommandText = "UPDATE Membresias SET FechaCancelacion = ActualizadoEn WHERE Estado = 'SUSPENDIDA';";
                cancelBackfillCmd.ExecuteNonQuery();
            }

            if (EnsureColumn(schemaConn, "Membresias", "AbonadoPeriodoAbiertoCOP", "DECIMAL(18,2) NOT NULL DEFAULT 0"))
            {
                // Una sola vez: lo abonado que no alcanzó a cubrir una cuota completa, como lo calculaba la versión anterior
                using var abonoBackfillCmd = schemaConn.CreateCommand();
                abonoBackfillCmd.CommandText = @"
                    UPDATE Membresias m
                    JOIN PlanesMembresia p ON p.Id = m.PlanMembresiaId
                    SET m.AbonadoPeriodoAbiertoCOP = MOD((
                        SELECT COALESCE(SUM(pg.MontoCOP), 0) FROM Pagos pg
                        WHERE pg.MembresiaId = m.Id AND pg.TipoPago = 'ABONO_PARCIAL'
                          AND pg.Estado = 'APROBADO' AND pg.EliminadoEn IS NULL), p.PrecioCOP)
                    WHERE p.PrecioCOP > 0;";
                abonoBackfillCmd.ExecuteNonQuery();
            }

            using var backfillCmd = schemaConn.CreateCommand();
            backfillCmd.CommandText = @"
                UPDATE Usuarios
                SET TipoDocumento = 'CC',
                    NumeroDocumento = CONCAT('PROV-', LPAD(Id, 6, '0')),
                    RequiereActualizarDocumento = 1
                WHERE NumeroDocumento = '' OR NumeroDocumento IS NULL;

                -- Una sola vez: solo las sedes que conservan el nombre del seed anterior. Sin la condición, cada
                -- arranque volvía a pisar el nombre que el administrador hubiera puesto a estas sedes
                UPDATE Sedes SET Nombre = 'ESCUELA' WHERE Id = 1 AND Nombre = 'Sede Principal Norte';
                UPDATE Sedes SET Nombre = 'CLUB' WHERE Id = 2 AND Nombre = 'Sede Sur';

                CREATE TABLE IF NOT EXISTS FichasMedicas (
                    Id INT AUTO_INCREMENT PRIMARY KEY,
                    UsuarioId INT NOT NULL UNIQUE,
                    Apellidos VARCHAR(100) NOT NULL DEFAULT '',
                    TipoDocumento VARCHAR(10) NOT NULL DEFAULT 'CC',
                    Identificacion VARCHAR(500) NOT NULL DEFAULT '',
                    TipoSangre VARCHAR(500) NOT NULL DEFAULT '',
                    Eps VARCHAR(500) NOT NULL DEFAULT '',
                    PolizaSeguro VARCHAR(500) NULL,
                    CreadoEn DATETIME NOT NULL,
                    ActualizadoEn DATETIME NOT NULL
                );

                CREATE TABLE IF NOT EXISTS Acudientes (
                    Id INT AUTO_INCREMENT PRIMARY KEY,
                    FichaMedicaId INT NOT NULL,
                    Orden INT NOT NULL DEFAULT 1,
                    Nombres VARCHAR(100) NOT NULL DEFAULT '',
                    Apellidos VARCHAR(100) NOT NULL DEFAULT '',
                    Telefono VARCHAR(500) NOT NULL DEFAULT '',
                    TipoDocumento VARCHAR(10) NOT NULL DEFAULT 'CC',
                    Identificacion VARCHAR(500) NOT NULL DEFAULT '',
                    TipoSangre VARCHAR(500) NOT NULL DEFAULT ''
                );

                CREATE TABLE IF NOT EXISTS LiquidacionesMensuales (
                    Id INT AUTO_INCREMENT PRIMARY KEY,
                    UsuarioId INT NOT NULL,
                    MembresiaId INT NULL,
                    Anio INT NOT NULL,
                    Mes INT NOT NULL,
                    DiasAsistidos INT NOT NULL DEFAULT 0,
                    PrecioBasePlanCOP DECIMAL(18,2) NOT NULL DEFAULT 0,
                    TipoLiquidacion VARCHAR(30) NOT NULL DEFAULT 'COMPLETO',
                    MontoLiquidadoCOP DECIMAL(18,2) NOT NULL DEFAULT 0,
                    Observacion VARCHAR(500) NULL,
                    LiquidadoPorId INT NULL,
                    FechaLiquidacion DATETIME NOT NULL,
                    UNIQUE KEY IX_Liquidacion_Usuario_Anio_Mes (UsuarioId, Anio, Mes)
                );

                CREATE TABLE IF NOT EXISTS MovimientosSaldoFavor (
                    Id INT AUTO_INCREMENT PRIMARY KEY,
                    UsuarioId INT NOT NULL,
                    MembresiaId INT NULL,
                    PagoId INT NULL,
                    Tipo VARCHAR(20) NOT NULL,
                    MontoCOP DECIMAL(18,2) NOT NULL,
                    Detalle VARCHAR(300) NOT NULL DEFAULT '',
                    RegistradoPorId INT NULL,
                    Fecha DATETIME(6) NOT NULL,
                    KEY IX_MovimientosSaldoFavor_UsuarioId (UsuarioId)
                );";
            backfillCmd.ExecuteNonQuery();

            using var createAuditCmd = schemaConn.CreateCommand();
            createAuditCmd.CommandText = @"
                CREATE TABLE IF NOT EXISTS AuditLogs (
                    Id INT AUTO_INCREMENT PRIMARY KEY,
                    UsuarioId INT NULL,
                    UsuarioNombre VARCHAR(200) NOT NULL DEFAULT '',
                    UsuarioCorreo VARCHAR(256) NOT NULL DEFAULT '',
                    Rol VARCHAR(50) NOT NULL DEFAULT 'ANONIMO',
                    Accion VARCHAR(50) NOT NULL DEFAULT '',
                    Entidad VARCHAR(100) NOT NULL DEFAULT '',
                    EntidadId VARCHAR(100) NULL,
                    MetodoHttp VARCHAR(20) NOT NULL DEFAULT '',
                    Ruta VARCHAR(300) NOT NULL DEFAULT '',
                    CodigoEstado INT NOT NULL DEFAULT 200,
                    Detalle VARCHAR(1000) NOT NULL DEFAULT '',
                    IpAddress VARCHAR(100) NULL,
                    FechaHoraColombia DATETIME NOT NULL
                );";
            createAuditCmd.ExecuteNonQuery();

            // Tokens del QR público del carnet: los genera la aplicación (CarnetQrTokenGenerator). Se completan
            // los vacíos y se reemplazan los UUID de versión 1 que dejaba el relleno anterior con UUID() de MariaDB.
            var weakTokenUserIds = new List<int>();
            using (var tokenSelectCmd = schemaConn.CreateCommand())
            {
                tokenSelectCmd.CommandText = "SELECT Id, CarnetQrToken FROM Usuarios;";
                using var tokenReader = tokenSelectCmd.ExecuteReader();
                while (tokenReader.Read())
                {
                    var currentToken = tokenReader.IsDBNull(1) ? null : tokenReader.GetString(1);
                    if (Sportify.Application.Security.CarnetQrTokenGenerator.NeedsRegeneration(currentToken))
                        weakTokenUserIds.Add(tokenReader.GetInt32(0));
                }
            }

            foreach (var weakTokenUserId in weakTokenUserIds)
            {
                using var tokenUpdateCmd = schemaConn.CreateCommand();
                tokenUpdateCmd.CommandText = "UPDATE Usuarios SET CarnetQrToken = @token WHERE Id = @id;";
                tokenUpdateCmd.Parameters.AddWithValue("@token", Sportify.Application.Security.CarnetQrTokenGenerator.NewToken());
                tokenUpdateCmd.Parameters.AddWithValue("@id", weakTokenUserId);
                tokenUpdateCmd.ExecuteNonQuery();
            }

            if (weakTokenUserIds.Count > 0)
                app.Logger.LogInformation("Se generaron {Count} tokens QR de carnet nuevos (vacíos o UUID de versión 1).", weakTokenUserIds.Count);
        }
        catch
        {
            // Ignorar si la base de datos no es accesible en entorno aislado
        
        }

        var passwordHash = BCrypt.Net.BCrypt.HashPassword("Admin123!");

        if (!context.Roles.Any())
        {
            context.Roles.AddRange(
                new Sportify.Domain.Entities.Rol { Id = 1, Nombre = "ADMIN" },
                new Sportify.Domain.Entities.Rol { Id = 2, Nombre = "CONTADOR" },
                new Sportify.Domain.Entities.Rol { Id = 3, Nombre = "ENTRENADOR" },
                new Sportify.Domain.Entities.Rol { Id = 4, Nombre = "MIEMBRO" }
            );
            context.SaveChanges();
        }

        if (!context.Usuarios.Any())
        {
            context.Usuarios.AddRange(
                new Sportify.Domain.Entities.Usuario { Id = 1, Nombre = "Admin", Apellido = "Sportify", Correo = "admin@sportify.com", ContrasenaHash = passwordHash },
                new Sportify.Domain.Entities.Usuario { Id = 2, Nombre = "Carlos", Apellido = "Contador", Correo = "contador@sportify.com", ContrasenaHash = passwordHash },
                new Sportify.Domain.Entities.Usuario { Id = 3, Nombre = "Eduardo", Apellido = "Entrenador", Correo = "entrenador@sportify.com", ContrasenaHash = passwordHash },
                new Sportify.Domain.Entities.Usuario { Id = 4, Nombre = "Mario", Apellido = "Miembro", Correo = "miembro@sportify.com", ContrasenaHash = passwordHash }
            );
            context.SaveChanges();

            context.UsuarioRoles.AddRange(
                new Sportify.Domain.Entities.UsuarioRol { UsuarioId = 1, RolId = 1 },
                new Sportify.Domain.Entities.UsuarioRol { UsuarioId = 2, RolId = 2 },
                new Sportify.Domain.Entities.UsuarioRol { UsuarioId = 3, RolId = 3 },
                new Sportify.Domain.Entities.UsuarioRol { UsuarioId = 4, RolId = 4 }
            );
            context.SaveChanges();
        }

        if (!context.Sedes.Any())
        {
            context.Sedes.AddRange(
                new Sportify.Domain.Entities.Sede { Id = 1, Nombre = "ESCUELA", Direccion = "Sede Formativa Escuela", Ciudad = "Bogota" },
                new Sportify.Domain.Entities.Sede { Id = 2, Nombre = "CLUB", Direccion = "Sede Competitiva Club", Ciudad = "Bogota" }
            );
            context.SaveChanges();
        }

        if (!context.PlanesMembresia.Any())
        {
            context.PlanesMembresia.AddRange(
                new Sportify.Domain.Entities.PlanMembresia { Id = 1, Nombre = "Plan Basico", PrecioCOP = 50000m, DuracionDias = 30 },
                new Sportify.Domain.Entities.PlanMembresia { Id = 2, Nombre = "Plan Premium", PrecioCOP = 120000m, DuracionDias = 30 }
            );
            context.SaveChanges();
        }

        if (!context.Membresias.Any())
        {
            // El pago de ejemplo cubre el primer periodo (hasta hace 10 días); FechaFin es el fin del que sigue en curso
            context.Membresias.Add(new Sportify.Domain.Entities.Membresia { Id = 1, UsuarioId = 4, PlanMembresiaId = 2, FechaInicio = DateTime.UtcNow.AddDays(-40), FechaFin = DateTime.UtcNow.AddDays(20), Estado = Sportify.Domain.Enums.EstadoMembresia.ACTIVA });
            context.SaveChanges();
        }

        if (!context.Pagos.Any())
        {
            context.Pagos.Add(new Sportify.Domain.Entities.Pago { Id = 1, UsuarioId = 4, MembresiaId = 1, MontoCOP = 120000m, FechaPago = DateTime.UtcNow.AddDays(-10), Estado = Sportify.Domain.Enums.EstadoPago.APROBADO, AprobadoPorId = 2 });
            context.SaveChanges();
        }

        if (!context.Competencias.Any())
        {
            context.Competencias.Add(new Sportify.Domain.Entities.Competencia { Id = 1, Nombre = "Torneo Relampago", Descripcion = "Torneo de fin de mes", FechaInicio = DateTime.UtcNow.AddDays(5), FechaFin = DateTime.UtcNow.AddDays(6), Ubicacion = "Sede Principal Norte", CreadoEn = DateTime.UtcNow });
            context.SaveChanges();
            context.InscripcionesCompetencia.Add(new Sportify.Domain.Entities.InscripcionCompetencia { Id = 1, UsuarioId = 4, CompetenciaId = 1, Estado = Sportify.Domain.Enums.EstadoInscripcion.CONFIRMADA, FechaInscripcion = DateTime.UtcNow });
            context.SaveChanges();
        }

        if (!context.Usuarios.Any(u => u.FechaNacimiento != null))
        {
            var mario = context.Usuarios.FirstOrDefault(u => u.Correo == "miembro@sportify.com");
            if (mario != null) mario.FechaNacimiento = DateTime.UtcNow.Date.AddYears(-19).AddDays(4);
            var eduardo = context.Usuarios.FirstOrDefault(u => u.Correo == "entrenador@sportify.com");
            if (eduardo != null) eduardo.FechaNacimiento = DateTime.UtcNow.Date.AddYears(-31).AddDays(14);
            context.SaveChanges();
        }

        if (!context.Entrenamientos.Any())
        {
            context.Entrenamientos.Add(new Sportify.Domain.Entities.Entrenamiento { Id = 1, SedeId = 1, EntrenadorId = 3, Titulo = "Entrenamiento Funcional", Descripcion = "Cardio", FechaHora = DateTime.UtcNow.AddDays(1), CapacidadMaxima = 20, CreadoEn = DateTime.UtcNow });
            context.SaveChanges();
        }
    }
    catch (Exception ex)
    {
        var logger = services.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Ocurrio un error inyectando la base de datos.");
    }
}

// Security Headers Middleware
app.Use(async (context, next) =>
{
    context.Response.Headers.Append("X-Content-Type-Options", "nosniff");
    // Las respuestas de la API son internas y con datos autenticados: no se pueden incrustar desde otro origen
    // (<img>, <script>, <iframe> sin CORS), excepto la fotografía pública del carnet virtual verificable por QR.
    var isPublicCarnetPhoto = HttpMethods.IsGet(context.Request.Method)
        && context.Request.Path.StartsWithSegments("/api/carnet/verify", StringComparison.OrdinalIgnoreCase)
        && context.Request.Path.Value?.EndsWith("/photo", StringComparison.OrdinalIgnoreCase) == true;
    context.Response.Headers.Append("Cross-Origin-Resource-Policy", isPublicCarnetPhoto ? "cross-origin" : "same-origin");
    // Ya no hace falta permitir que el frontend enmarque respuestas de la API: los documentos se muestran
    // desde un blob descargado con sesión, así que ninguna página puede incrustar la API en un iframe
    context.Response.Headers.Append("Content-Security-Policy", "frame-ancestors 'none'");
    context.Response.Headers.Append("X-Frame-Options", "DENY");
    context.Response.Headers.Append("X-XSS-Protection", "1; mode=block");
    await next();
});

// Auditoría por fuera del manejador de excepciones y de la autorización: así también quedan registrados los
// intentos rechazados (401/403 de [Authorize], CSRF, 429) y las peticiones que terminan en excepción, con el
// código de estado que realmente recibió el cliente. El usuario autenticado se lee al volver de la tubería.
app.UseMiddleware<GlobalAuditMiddleware>();

// Registrar Global Exception Handler (.NET 8+)
app.UseExceptionHandler();

// Habilitar compression
app.UseResponseCompression();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference();
}

// La API no sirve archivos estáticos: los comprobantes subidos solo salen por su endpoint autenticado.

app.UseCors("AllowFrontend");

app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<CsrfValidationMiddleware>();
app.UseMiddleware<TenantRlsMiddleware>();
app.UseRateLimiter();

// Mapear Health Checks consistente en /api/health con salida JSON estructurada
app.MapHealthChecks("/api/health", new HealthCheckOptions
{
    ResponseWriter = async (context, report) =>
    {
        context.Response.ContentType = "application/json; charset=utf-8";
        var payload = new
        {
            status = report.Status.ToString(),
            service = "Sportify.Api (.NET Core)",
            timestamp = DateTime.UtcNow,
            checks = report.Entries.Select(e => new
            {
                name = e.Key,
                status = e.Value.Status.ToString(),
                durationMs = e.Value.Duration.TotalMilliseconds
            })
        };
        await context.Response.WriteAsync(JsonSerializer.Serialize(payload));
    }
});

// Endpoint puente interservicios hacia microservicio1 (:5101) y microservicio2 (:5102)
app.MapGet("/api/microservices/status", async (IHttpClientFactory httpClientFactory, IConfiguration configuration) =>
{
    var client = httpClientFactory.CreateClient();
    client.Timeout = TimeSpan.FromSeconds(2);

    // En local son localhost; en Docker se resuelven por nombre de servicio (Microservices__Ms1AuthUrl=http://ms1:5101)
    var ms1Url = (configuration["Microservices:Ms1AuthUrl"] ?? "http://localhost:5101").TrimEnd('/');
    var ms2Url = (configuration["Microservices:Ms2ReportsUrl"] ?? "http://localhost:5102").TrimEnd('/');

    var ms1Online = false;
    var ms2Online = false;

    try
    {
        var res1 = await client.GetAsync($"{ms1Url}/health");
        ms1Online = res1.IsSuccessStatusCode;
    }
    catch { }

    try
    {
        var res2 = await client.GetAsync($"{ms2Url}/health");
        ms2Online = res2.IsSuccessStatusCode;
    }
    catch { }

    return Results.Ok(new
    {
        coreApi = "Healthy",
        microservicio1Auth = new { port = 5101, online = ms1Online },
        microservicio2Reports = new { port = 5102, online = ms2Online },
        checkedAt = DateTime.UtcNow
    });
});

app.MapControllers();

app.Run();
