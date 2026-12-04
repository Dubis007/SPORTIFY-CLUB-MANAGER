using System.Collections.Concurrent;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using MySql.Data.MySqlClient;

namespace Sportify.Infrastructure.Persistence;

/// <summary>
/// Evolución idempotente de esquema para el modelo SaaS multi-club (tablas <c>Clubes</c> y <c>PagosLicenciaClub</c>,
/// columnas <c>ClubId</c>, <c>CodigoOficial</c> de sedes oficiales por club y aprovisionamiento del rol <c>SUPERADMIN</c>).
/// Opera tanto sobre bases existentes como sobre bases recién creadas en pruebas aisladas sin modificar <c>Program.cs</c>.
/// </summary>
public static class MultiClubSchemaInitializer
{
    private static readonly ConcurrentDictionary<string, bool> FullyInitializedDatabases = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// SQL idempotente que asegura los 5 roles (con <c>Descripcion</c> y <c>CreadoEn</c> válidos para evitar fechas
    /// <c>0000-00-00</c> en MariaDB sobre bases preexistentes), repara cualquier <c>CreadoEn</c> en cero y sella las sedes oficiales.
    /// </summary>
    public const string EnsureRolesAndOfficialSedesSql = @"
                    INSERT IGNORE INTO Roles (Id, Nombre, Descripcion, CreadoEn) VALUES
                        (1, 'ADMIN', 'Administrador de club', UTC_TIMESTAMP()),
                        (2, 'CONTADOR', 'Contador financiero de club', UTC_TIMESTAMP()),
                        (3, 'ENTRENADOR', 'Entrenador deportivo de club', UTC_TIMESTAMP()),
                        (4, 'MIEMBRO', 'Deportista miembro de club', UTC_TIMESTAMP()),
                        (5, 'SUPERADMIN', 'Propietario global SaaS multi-club', UTC_TIMESTAMP());

                    UPDATE Roles
                    SET CreadoEn = UTC_TIMESTAMP()
                    WHERE CAST(CreadoEn AS CHAR) LIKE '0000%';

                    UPDATE Roles
                    SET Descripcion = 'Propietario global SaaS multi-club'
                    WHERE Nombre = 'SUPERADMIN' AND (Descripcion IS NULL OR Descripcion = '');

                    UPDATE Sedes SET CodigoOficial = 'ESCUELA' WHERE Id = 1 AND CodigoOficial IS NULL;
                    UPDATE Sedes SET CodigoOficial = 'CLUB' WHERE Id = 2 AND CodigoOficial IS NULL;";

    public static bool EnsureSchemaAndBackfill(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            return false;

        try
        {
            var builder = new MySqlConnectionStringBuilder(connectionString)
            {
                ConnectionTimeout = 3
            };
            var cacheKey = $"{builder.Server}:{builder.Port}/{builder.Database}";
            if (FullyInitializedDatabases.ContainsKey(cacheKey))
                return true;

            using var conn = new MySqlConnection(builder.ConnectionString);
            conn.Open();

            if (!TableExists(conn, "Usuarios") || !TableExists(conn, "Sedes"))
                return false;

            using (var createClubsCmd = conn.CreateCommand())
            {
                createClubsCmd.CommandText = @"
                    CREATE TABLE IF NOT EXISTS Clubes (
                        Id INT AUTO_INCREMENT PRIMARY KEY,
                        Nombre VARCHAR(150) NOT NULL,
                        Codigo VARCHAR(80) NOT NULL,
                        Nit VARCHAR(50) NULL,
                        CorreoContacto VARCHAR(256) NULL,
                        TelefonoContacto VARCHAR(50) NULL,
                        Ciudad VARCHAR(100) NOT NULL DEFAULT 'Bogotá',
                        PlanLicencia VARCHAR(30) NOT NULL DEFAULT 'MENSUAL',
                        ValorLicenciaCOP DECIMAL(18,2) NOT NULL DEFAULT 180000,
                        EstadoLicencia VARCHAR(30) NOT NULL DEFAULT 'ACTIVO',
                        Activo TINYINT(1) NOT NULL DEFAULT 1,
                        FechaInicioLicencia DATETIME NOT NULL,
                        FechaVencimientoLicencia DATETIME NOT NULL,
                        DiasGracia INT NOT NULL DEFAULT 5,
                        MotivoSuspension VARCHAR(500) NULL,
                        CreadoEn DATETIME NOT NULL,
                        ActualizadoEn DATETIME NOT NULL,
                        UNIQUE KEY IX_Clubes_Codigo (Codigo)
                    );

                    INSERT IGNORE INTO Clubes (
                        Id, Nombre, Codigo, Ciudad, PlanLicencia, ValorLicenciaCOP,
                        EstadoLicencia, Activo, FechaInicioLicencia, FechaVencimientoLicencia,
                        DiasGracia, CreadoEn, ActualizadoEn
                    ) VALUES (
                        1, 'Sportify Club Principal', 'sportify-principal', 'Bogotá', 'ANUAL', 0,
                        'ACTIVO', 1, '2024-01-01 00:00:00', '2028-12-31 00:00:00',
                        5, UTC_TIMESTAMP(), UTC_TIMESTAMP()
                    );

                    CREATE TABLE IF NOT EXISTS PagosLicenciaClub (
                        Id INT AUTO_INCREMENT PRIMARY KEY,
                        ClubId INT NOT NULL,
                        MontoCOP DECIMAL(18,2) NOT NULL,
                        PlanLicencia VARCHAR(30) NOT NULL DEFAULT 'MENSUAL',
                        PeriodoCubierto VARCHAR(100) NOT NULL DEFAULT '',
                        MetodoPago VARCHAR(50) NOT NULL DEFAULT 'TRANSFERENCIA',
                        Referencia VARCHAR(120) NULL,
                        FechaPago DATETIME NOT NULL,
                        FechaVencimientoAnterior DATETIME NULL,
                        NuevaFechaVencimiento DATETIME NOT NULL,
                        Observaciones VARCHAR(500) NULL,
                        RegistradoPorId INT NULL,
                        RegistradoPorNombre VARCHAR(200) NOT NULL DEFAULT '',
                        CreadoEn DATETIME NOT NULL,
                        KEY IX_PagosLicenciaClub_ClubId (ClubId)
                    );";
                createClubsCmd.ExecuteNonQuery();
            }

            EnsureColumn(conn, "Usuarios", "ClubId", "INT NULL DEFAULT 1");
            EnsureColumn(conn, "Sedes", "ClubId", "INT NOT NULL DEFAULT 1");
            EnsureColumn(conn, "Sedes", "CodigoOficial", "VARCHAR(20) NULL");
            EnsureColumn(conn, "PlanesMembresia", "ClubId", "INT NOT NULL DEFAULT 1");
            EnsureColumn(conn, "Membresias", "ClubId", "INT NOT NULL DEFAULT 1");
            EnsureColumn(conn, "Pagos", "ClubId", "INT NOT NULL DEFAULT 1");
            EnsureColumn(conn, "Entrenamientos", "ClubId", "INT NOT NULL DEFAULT 1");
            EnsureColumn(conn, "Competencias", "ClubId", "INT NOT NULL DEFAULT 1");

            var hasAuditLogs = TableExists(conn, "AuditLogs");
            if (hasAuditLogs)
                EnsureColumn(conn, "AuditLogs", "ClubId", "INT NULL");

            var hasLiquidaciones = TableExists(conn, "LiquidacionesMensuales");
            if (hasLiquidaciones)
                EnsureColumn(conn, "LiquidacionesMensuales", "ClubId", "INT NOT NULL DEFAULT 1");

            using (var backfillCmd = conn.CreateCommand())
            {
                backfillCmd.CommandText = @"
                    UPDATE Sedes SET CodigoOficial = 'ESCUELA' WHERE Id = 1 AND CodigoOficial IS NULL;
                    UPDATE Sedes SET CodigoOficial = 'CLUB' WHERE Id = 2 AND CodigoOficial IS NULL;";
                backfillCmd.ExecuteNonQuery();
            }

            if (hasAuditLogs && hasLiquidaciones)
            {
                MembershipPlanSnapshotSchema.EnsureColumnsAndBackfill(connectionString);
                FullyInitializedDatabases[cacheKey] = true;
                return true;
            }

            return false;
        }
        catch
        {
            return false;
        }
    }

    public static void EnsureSuperAdminBootstrap(string connectionString, IConfiguration configuration)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            return;

        EnsureSchemaAndBackfill(connectionString);

        try
        {
            var builder = new MySqlConnectionStringBuilder(connectionString)
            {
                ConnectionTimeout = 3
            };
            using var conn = new MySqlConnection(builder.ConnectionString);
            conn.Open();

            if (!TableExists(conn, "Roles") || !TableExists(conn, "Usuarios") || !TableExists(conn, "UsuarioRoles"))
                return;

            using (var roleCmd = conn.CreateCommand())
            {
                roleCmd.CommandText = EnsureRolesAndOfficialSedesSql;
                roleCmd.ExecuteNonQuery();
            }

            int superAdminRoleId;
            using (var getRoleIdCmd = conn.CreateCommand())
            {
                getRoleIdCmd.CommandText = "SELECT Id FROM Roles WHERE Nombre = 'SUPERADMIN' LIMIT 1;";
                superAdminRoleId = Convert.ToInt32(getRoleIdCmd.ExecuteScalar());
            }

            using (var checkExistingCmd = conn.CreateCommand())
            {
                checkExistingCmd.CommandText = @"
                    SELECT COUNT(*) FROM UsuarioRoles WHERE RolId = @rolId;";
                checkExistingCmd.Parameters.AddWithValue("@rolId", superAdminRoleId);
                if (Convert.ToInt64(checkExistingCmd.ExecuteScalar()) > 0)
                {
                    using var fixNullClubCmd = conn.CreateCommand();
                    fixNullClubCmd.CommandText = @"
                        UPDATE Usuarios u
                        JOIN UsuarioRoles ur ON ur.UsuarioId = u.Id
                        SET u.ClubId = NULL
                        WHERE ur.RolId = @rolId AND u.ClubId IS NOT NULL;";
                    fixNullClubCmd.Parameters.AddWithValue("@rolId", superAdminRoleId);
                    fixNullClubCmd.ExecuteNonQuery();
                    return;
                }
            }

            var configuredEmail = (configuration["SuperAdmin:Email"] ?? "superadmin@sportify.com").Trim();
            var configuredPassword = configuration["SuperAdmin:InitialPassword"];
            string? passwordHash = !string.IsNullOrWhiteSpace(configuredPassword)
                ? BCrypt.Net.BCrypt.HashPassword(configuredPassword)
                : null;

            if (string.IsNullOrWhiteSpace(passwordHash))
            {
                using var hashCmd = conn.CreateCommand();
                hashCmd.CommandText = "SELECT ContrasenaHash FROM Usuarios WHERE ContrasenaHash <> '' ORDER BY Id ASC LIMIT 1;";
                passwordHash = hashCmd.ExecuteScalar()?.ToString();
            }

            if (string.IsNullOrWhiteSpace(passwordHash))
                return;

            long superAdminUserId;
            using (var existingUserCmd = conn.CreateCommand())
            {
                existingUserCmd.CommandText = "SELECT Id FROM Usuarios WHERE Correo = @correo LIMIT 1;";
                existingUserCmd.Parameters.AddWithValue("@correo", configuredEmail);
                var existingObj = existingUserCmd.ExecuteScalar();
                if (existingObj is not null && existingObj != DBNull.Value)
                {
                    superAdminUserId = Convert.ToInt64(existingObj);
                    using var clearClubCmd = conn.CreateCommand();
                    clearClubCmd.CommandText = "UPDATE Usuarios SET ClubId = NULL, Activo = 1 WHERE Id = @uid;";
                    clearClubCmd.Parameters.AddWithValue("@uid", superAdminUserId);
                    clearClubCmd.ExecuteNonQuery();
                }
                else
                {
                    using var insertUserCmd = conn.CreateCommand();
                    insertUserCmd.CommandText = @"
                        INSERT INTO Usuarios (
                            ClubId, Nombre, Apellido, Correo, ContrasenaHash,
                            TipoDocumento, NumeroDocumento, RequiereActualizarDocumento,
                            PreferenciaTema, Activo, SolicitaCambioClave, IntentosFallidos,
                            CreadoEn, ActualizadoEn
                        ) VALUES (
                            NULL, 'Super', 'Administrador', @correo, @hash,
                            'CC', '1000000005', 0,
                            'system', 1, 0, 0,
                            UTC_TIMESTAMP(), UTC_TIMESTAMP()
                        );";
                    insertUserCmd.Parameters.AddWithValue("@correo", configuredEmail);
                    insertUserCmd.Parameters.AddWithValue("@hash", passwordHash);
                    insertUserCmd.ExecuteNonQuery();
                    superAdminUserId = insertUserCmd.LastInsertedId;
                }
            }

            using (var assignRoleCmd = conn.CreateCommand())
            {
                assignRoleCmd.CommandText = @"
                    INSERT IGNORE INTO UsuarioRoles (UsuarioId, RolId, AsignadoEn)
                    VALUES (@uid, @rid, UTC_TIMESTAMP());";
                assignRoleCmd.Parameters.AddWithValue("@uid", superAdminUserId);
                assignRoleCmd.Parameters.AddWithValue("@rid", superAdminRoleId);
                assignRoleCmd.ExecuteNonQuery();
            }
        }
        catch
        {
            // En pruebas unitarias sin MySQL activo el arranque no debe interrumpirse.
        }
    }

    private static bool TableExists(MySqlConnection conn, string table)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT COUNT(*) FROM information_schema.TABLES
            WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = @t;";
        cmd.Parameters.AddWithValue("@t", table);
        return Convert.ToInt64(cmd.ExecuteScalar()) > 0;
    }

    private static bool EnsureColumn(MySqlConnection conn, string table, string column, string definition)
    {
        using var checkCmd = conn.CreateCommand();
        checkCmd.CommandText = @"
            SELECT COUNT(*) FROM information_schema.COLUMNS
            WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = @t AND COLUMN_NAME = @c;";
        checkCmd.Parameters.AddWithValue("@t", table);
        checkCmd.Parameters.AddWithValue("@c", column);
        if (Convert.ToInt64(checkCmd.ExecuteScalar()) > 0)
            return false;

        using var alterCmd = conn.CreateCommand();
        alterCmd.CommandText = $"ALTER TABLE {table} ADD COLUMN {column} {definition};";
        alterCmd.ExecuteNonQuery();
        return true;
    }
}

/// <summary>
/// Garantiza que cuando <c>Database.Migrate()</c> acaba de crear las tablas base en una BD vacía (ej. <c>sportify_e2e</c>),
/// las columnas multi-club existan antes de la primera consulta EF Core sobre <c>Usuarios</c> o <c>Sedes</c>.
/// </summary>
public sealed class MultiClubSchemaInterceptor : DbConnectionInterceptor
{
    private readonly string _connectionString;

    public MultiClubSchemaInterceptor(string connectionString)
    {
        _connectionString = connectionString;
    }

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        MultiClubSchemaInitializer.EnsureSchemaAndBackfill(_connectionString);
        base.ConnectionOpened(connection, eventData);
    }

    public override Task ConnectionOpenedAsync(
        DbConnection connection,
        ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        MultiClubSchemaInitializer.EnsureSchemaAndBackfill(_connectionString);
        return base.ConnectionOpenedAsync(connection, eventData, cancellationToken);
    }
}

/// <summary>
/// Servicio de arranque que asegura el rol <c>SUPERADMIN</c> y su cuenta inicial una vez completadas las migraciones y semillas.
/// </summary>
public sealed class MultiClubBootstrapHostedService : IHostedService
{
    private readonly string _connectionString;
    private readonly IConfiguration _configuration;

    public MultiClubBootstrapHostedService(string connectionString, IConfiguration configuration)
    {
        _connectionString = connectionString;
        _configuration = configuration;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        MultiClubSchemaInitializer.EnsureSuperAdminBootstrap(_connectionString, _configuration);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
