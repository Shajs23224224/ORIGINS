using Microsoft.Data.Sqlite;
using Origins.Core;

namespace Origins.Data;

// Esta base es independiente del laboratorio de la fase 2 y de las tablas de TShock.
internal static class Database
{
    public const string FileName = "perfiles.sqlite";
    public const int Version = 9;
    private const int AppId = 0x4f524947; // ORIG

    public static void Prepare(string folder)
    {
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(folder, FileName), ForeignKeys = true,
            Pooling = false, DefaultTimeout = 2
        };
        using var db = new SqliteConnection(builder.ToString());
        db.Open();
        using var tx = db.BeginTransaction();
        var version = Number(db, "PRAGMA user_version;", tx);
        var id = Number(db, "PRAGMA application_id;", tx);

        if (version == 0 && id == 0 && Schema(db, tx).Count == 0)
        {
            Execute(db, Resource.Read("002.sql"), tx);
        }
        else if (version == 1 && id == 0)
        {
            CheckSchema(db, "001.sql", tx);
            CheckIntegrity(db, tx);
            Execute(db, """
                ALTER TABLE ability RENAME TO old_ability;
                ALTER TABLE mutation RENAME TO old_mutation;
                ALTER TABLE profile RENAME TO old_profile;
                """, tx);
            Execute(db, Resource.Read("002.sql"), tx);
            Execute(db, """
                INSERT INTO profile SELECT * FROM old_profile;
                INSERT INTO ability SELECT * FROM old_ability;
                INSERT INTO mutation SELECT * FROM old_mutation;
                DROP TABLE old_ability;
                DROP TABLE old_mutation;
                DROP TABLE old_profile;
                """, tx);
        }
        else if (version is not (2 or 3 or 4 or 5 or 6 or 7 or 8 or Version) || id != AppId)
        {
            throw new InvalidDataException("Base ajena o versión SQLite de ORIGINS no compatible.");
        }
        if (version < 3)
        {
            CheckSchema(db, "002.sql", tx);
            CheckIntegrity(db, tx);
            Execute(db, Resource.Read("003.sql"), tx);
        }
        if (version < 4)
        {
            CheckSchema(db, "003.sql", tx);
            CheckIntegrity(db, tx);
            Execute(db, Resource.Read("004.sql"), tx);
        }
        if (version < 5)
        {
            CheckSchema(db, "004.sql", tx);
            CheckIntegrity(db, tx);
            Execute(db, Resource.Read("005.sql"), tx);
        }
        if (version < 6)
        {
            CheckSchema(db, "005.sql", tx);
            CheckIntegrity(db, tx);
            Execute(db, Resource.Read("006.sql"), tx);
        }
        if (version < 7)
        {
            CheckSchema(db, "006.sql", tx);
            CheckIntegrity(db, tx);
            Execute(db, Resource.Read("007.sql"), tx);
        }
        if (version < 8)
        {
            CheckSchema(db, "007.sql", tx);
            CheckIntegrity(db, tx);
            Execute(db, Resource.Read("008.sql"), tx);
        }
        if (version < 9)
        {
            CheckSchema(db, "008.sql", tx);
            CheckIntegrity(db, tx);
            Execute(db, Resource.Read("009.sql"), tx);
        }
        CheckSchema(db, "009.sql", tx);
        CheckIntegrity(db, tx);
        if (Number(db, "SELECT count(*) FROM profile LEFT JOIN progress USING(account_id) WHERE progress.account_id IS NULL", tx) != 0)
            throw new InvalidDataException("Faltan filas de progreso. Se conserva la base de perfiles.");
        tx.Commit();
    }

    private static void CheckSchema(SqliteConnection db, string file, SqliteTransaction tx)
    {
        using var model = new SqliteConnection("Data Source=:memory:;Pooling=False");
        model.Open();
        if (file is "003.sql" or "004.sql" or "005.sql" or "006.sql" or "007.sql" or "008.sql" or "009.sql") Execute(model, Resource.Read("002.sql"), null);
        if (file is "004.sql" or "005.sql" or "006.sql" or "007.sql" or "008.sql" or "009.sql") Execute(model, Resource.Read("003.sql"), null);
        if (file is "005.sql" or "006.sql" or "007.sql" or "008.sql" or "009.sql") Execute(model, Resource.Read("004.sql"), null);
        if (file is "006.sql" or "007.sql" or "008.sql" or "009.sql") Execute(model, Resource.Read("005.sql"), null);
        if (file is "007.sql" or "008.sql" or "009.sql") Execute(model, Resource.Read("006.sql"), null);
        if (file is "008.sql" or "009.sql") Execute(model, Resource.Read("007.sql"), null);
        if (file == "009.sql") Execute(model, Resource.Read("008.sql"), null);
        Execute(model, Resource.Read(file), null);
        if (!Schema(model, null).SequenceEqual(Schema(db, tx)))
            throw new InvalidDataException("El esquema de ORIGINS ha cambiado. Se conserva la base.");
    }

    private static void CheckIntegrity(SqliteConnection db, SqliteTransaction tx)
    {
        using var command = db.CreateCommand();
        command.Transaction = tx;
        command.CommandText = "PRAGMA quick_check;";
        if (!Equals(command.ExecuteScalar(), "ok"))
            throw new InvalidDataException("Falló quick_check de SQLite.");
        command.CommandText = "PRAGMA foreign_key_check;";
        if (command.ExecuteScalar() != null)
            throw new InvalidDataException("Hay filas sin perfil en la base de perfiles.");
    }

    private static List<string> Schema(SqliteConnection db, SqliteTransaction? tx)
    {
        using var command = db.CreateCommand();
        command.Transaction = tx;
        command.CommandText = """
            SELECT sql FROM sqlite_master WHERE name NOT GLOB 'sqlite_*' AND sql IS NOT NULL
            ORDER BY type,name;
            """;
        using var reader = command.ExecuteReader();
        List<string> result = [];
        while (reader.Read()) result.Add(reader.GetString(0).ReplaceLineEndings("\n"));
        return result;
    }

    private static long Number(SqliteConnection db, string sql, SqliteTransaction tx)
    {
        using var command = db.CreateCommand();
        command.Transaction = tx;
        command.CommandText = sql;
        return Convert.ToInt64(command.ExecuteScalar());
    }

    private static void Execute(SqliteConnection db, string sql, SqliteTransaction? tx)
    {
        using var command = db.CreateCommand();
        command.Transaction = tx;
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}

