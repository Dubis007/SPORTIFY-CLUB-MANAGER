using MySql.Data.MySqlClient;

namespace Sportify.Infrastructure.Persistence;

/// <summary>
/// Garantiza de forma idempotente las columnas de condiciones pactadas (<c>PrecioPactadoCOP</c> y
/// <c>DuracionDiasPactada</c>) en bases de datos ya existentes antes de que EF Core consulte <c>Membresias</c>,
/// copiando una sola vez los valores vigentes de <c>PlanesMembresia</c> a las membresías heredadas.
/// En bases nuevas vacías no hace nada para que <c>EnsureCreated()</c> cree la tabla completa.
/// </summary>
internal static class MembershipPlanSnapshotSchema
{
    public static void EnsureColumnsAndBackfill(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
            return;

        try
        {
            var builder = new MySqlConnectionStringBuilder(connectionString)
            {
                ConnectionTimeout = 3
            };

            using var conn = new MySqlConnection(builder.ConnectionString);
            conn.Open();

            using (var tableCmd = conn.CreateCommand())
            {
                tableCmd.CommandText = @"
                    SELECT COUNT(*) FROM information_schema.TABLES
                    WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'Membresias';";
                if (Convert.ToInt64(tableCmd.ExecuteScalar()) == 0)
                    return;
            }

            var addedPrecio = EnsureColumn(conn, "Membresias", "PrecioPactadoCOP", "DECIMAL(18,2) NULL");
            var addedDuracion = EnsureColumn(conn, "Membresias", "DuracionDiasPactada", "INT NULL");

            if (addedPrecio || addedDuracion)
            {
                using var backfillCmd = conn.CreateCommand();
                backfillCmd.CommandText = @"
                    UPDATE Membresias m
                    JOIN PlanesMembresia p ON p.Id = m.PlanMembresiaId
                    SET m.PrecioPactadoCOP = COALESCE(m.PrecioPactadoCOP, p.PrecioCOP),
                        m.DuracionDiasPactada = COALESCE(m.DuracionDiasPactada, p.DuracionDias)
                    WHERE m.PrecioPactadoCOP IS NULL OR m.DuracionDiasPactada IS NULL;";
                backfillCmd.ExecuteNonQuery();
            }
        }
        catch
        {
            // En pruebas aisladas o cuando la base aún no ha sido creada, el arranque continúa sin bloquearse.
        }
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
