using Microsoft.EntityFrameworkCore;
using System.Data;

namespace Monitorizare.Server.Data;

/// <summary>Repară numai schema istorică cunoscută; nu recreează baza și păstrează datele operaționale.</summary>
public static class SchemaEnsurer
{
    public static void Ensure(AppDb db)
    {
        var conn = db.Database.GetDbConnection();
        var opened = conn.State != ConnectionState.Open;
        if (opened) conn.Open();
        try
        {
            using var tx = conn.BeginTransaction();
            void Run(string sql)
            {
                using var command = conn.CreateCommand();
                command.Transaction = tx;
                command.CommandText = sql;
                command.ExecuteNonQuery();
            }
            HashSet<string> Columns(string table)
            {
                using var command = conn.CreateCommand();
                command.Transaction = tx;
                command.CommandText = $"PRAGMA table_info(\"{table}\")";
                using var reader = command.ExecuteReader();
                var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                while (reader.Read()) result.Add(reader.GetString(1));
                return result;
            }
            void AddColumn(string table, string name, string declaration)
            {
                var columns = Columns(table);
                if (columns.Count > 0 && !columns.Contains(name))
                    Run($"ALTER TABLE \"{table}\" ADD COLUMN \"{name}\" {declaration}");
            }
            Run("PRAGMA secure_delete=ON");
            AddColumn("Employees", "LastSeenUtc", "TEXT NULL");
            AddColumn("Employees", "DepartmentId", "INTEGER NULL");
            AddColumn("Employees", "AgentVersion", "TEXT NULL");
            AddColumn("Settings", "EnrollmentSecret", "TEXT NOT NULL DEFAULT ''");
            if (Columns("Settings").Contains("KeystrokesEnabled"))
            {
                Run("UPDATE \"Settings\" SET \"KeystrokesEnabled\"=0");
                Run("ALTER TABLE \"Settings\" DROP COLUMN \"KeystrokesEnabled\"");
            }
            // EF generează scriptul modelului; acesta conține DDL și seed static, fără date de la utilizatori.
            foreach (var statement in db.Database.GenerateCreateScript().Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (statement.StartsWith("CREATE TABLE ", StringComparison.Ordinal))
                    Run(statement.Replace("CREATE TABLE ", "CREATE TABLE IF NOT EXISTS ", StringComparison.Ordinal));
                else if (statement.StartsWith("CREATE UNIQUE INDEX ", StringComparison.Ordinal))
                    Run(statement.Replace("CREATE UNIQUE INDEX ", "CREATE UNIQUE INDEX IF NOT EXISTS ", StringComparison.Ordinal));
                else if (statement.StartsWith("CREATE INDEX ", StringComparison.Ordinal))
                    Run(statement.Replace("CREATE INDEX ", "CREATE INDEX IF NOT EXISTS ", StringComparison.Ordinal));
                else if (statement.StartsWith("INSERT INTO ", StringComparison.Ordinal))
                    Run(statement.Replace("INSERT INTO ", "INSERT OR IGNORE INTO ", StringComparison.Ordinal));
            }
            Run("DROP TABLE IF EXISTS \"Keystrokes\"");
            Run("UPDATE \"Settings\" SET \"ScreenshotsEnabled\"=0 WHERE \"ScreenshotsEnabled\"<>0");
            Run("UPDATE \"Sessions\" SET \"WindowTitle\"='' WHERE \"WindowTitle\"<>''");
            Run("DELETE FROM \"OpenFiles\"");
            tx.Commit();
        }
        finally { if (opened) conn.Close(); }
    }
}
