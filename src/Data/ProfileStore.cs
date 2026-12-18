using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Origins.Application;

namespace Origins.Data;

internal sealed class ProfileStore(string folder) : IStore
{
    private SqliteConnection? _connection;
    private SqliteConnection Connection
    {
        get
        {
            if (_connection != null) return _connection;
            var db = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = Path.Combine(folder, Database.FileName),
                Mode = SqliteOpenMode.ReadWrite, Pooling = false, ForeignKeys = true, DefaultTimeout = 1
            }.ToString());
            try
            {
                db.Open();
                using var cmd = db.CreateCommand();
                cmd.CommandText = "PRAGMA synchronous=FULL;";
                cmd.ExecuteNonQuery();
                _connection = db;
                return db;
            }
            catch { db.Dispose(); throw; }
        }
    }

    public void Dispose()
    {
        _connection?.Dispose();
        _connection = null;
    }

    private static SqliteCommand Command(SqliteTransaction tx, string sql, params object[] values)
    {
        var cmd = tx.Connection!.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        for (var i = 0; i < values.Length; i++) cmd.Parameters.AddWithValue("$"+i, values[i]);
        return cmd;
    }

    private static void Run(SqliteTransaction tx, string sql, params object[] values)
    {
        using var cmd = Command(tx, sql, values);
        cmd.ExecuteNonQuery();
    }

    private static void Check(Visit visit)
    {
        if (visit.Owner.Id <= 0 || visit.Key == Guid.Empty || visit.Owner.Registered is not { Length: <= 128 })
            throw new InvalidDataException("Identidad de sesión no válida.");
    }

    public Profile Checkpoint(Visit visit, ClockSample sample, bool opening)
    {
        Check(visit);
        if (sample.Connected < 0 || sample.Alive < 0 || sample.Alive > sample.Connected || sample.BloodAlive < 0 || sample.BloodAlive > sample.Alive || sample.Utc < 0)
            throw new InvalidDataException("Duración de sesión inválida.");
        using var tx = Connection.BeginTransaction();
        var id = visit.Owner.Id;
        string key = visit.Key.ToString("N");
        if (opening)
        {
            Run(tx, """
                INSERT INTO profile(account_id,race,stage,blood)
                VALUES($0,'sin_elegir','inicial',0) ON CONFLICT(account_id) DO NOTHING
                """, id);
            Run(tx, """
                INSERT INTO progress(account_id,registered,created_utc,seen_utc)
                VALUES($0,$1,$2,$2) ON CONFLICT(account_id) DO NOTHING
                """, id, visit.Owner.Registered, sample.Utc);
        }

        long previous, alive, bloodAlive, bloodClock;
        bool newVisit;
        using (var cmd = Command(tx, "SELECT registered,visit_key,visit_ms,visit_alive_ms,visit_blood_ms,blood_clock_ms FROM progress WHERE account_id=$0",id))
        using (var row = cmd.ExecuteReader())
        {
            if (!row.Read()) throw new InvalidDataException("Perfil ausente para una sesión activa.");
            if (!row.IsDBNull(0) && row.GetString(0) != visit.Owner.Registered)
                throw new InvalidDataException("La fecha de registro difiere. Perfil aislado para revisar la identidad de la cuenta.");
            newVisit = row.IsDBNull(1) || row.GetString(1) != key;
            if (newVisit && !opening) throw new InvalidDataException("La sesión ya fue sustituida.");
            previous = newVisit ? 0 : row.GetInt64(2);
            alive = newVisit ? 0 : row.GetInt64(3);
            bloodAlive = newVisit ? 0 : row.GetInt64(4);
            bloodClock = row.GetInt64(5);
        }

        // Guardar totales de la visita evita sumar dos veces una escritura repetida.
        if (sample.Connected >= previous && sample.Alive >= alive && sample.BloodAlive >= bloodAlive)
        {
            long elapsed = sample.Connected - previous, living = sample.Alive - alive;
            long bloodElapsed = sample.BloodAlive - bloodAlive;
            if (living > elapsed || bloodElapsed > living)
                throw new InvalidDataException("El tiempo elegible supera el transcurrido.");
            // No se usa el reloj histórico de v3 para cobrar minutos anteriores.
            long bloodTotal = checked(bloodClock + bloodElapsed);
            long minutes = bloodTotal / 60000;
            Run(tx, """
                UPDATE progress SET registered=coalesce(registered,$1),
                  created_utc=CASE WHEN created_utc=0 THEN $2 ELSE created_utc END,
                  seen_utc=max(seen_utc,$2),visits=visits+$3,played_ms=played_ms+$4,
                  alive_ms=alive_ms+$5,visit_key=$6,visit_ms=$7,visit_alive_ms=$8,
                  visit_blood_ms=$9,blood_clock_ms=$10
                  WHERE account_id=$0
                """, id, visit.Owner.Registered, sample.Utc, newVisit ? 1 : 0, elapsed, living, key, sample.Connected, sample.Alive, sample.BloodAlive, bloodTotal % 60000);
            Run(tx, "UPDATE profile SET online_ms=(online_ms+$1)%60000 WHERE account_id=$0", id, living);
            if (bloodElapsed > 0)
            {
                var before = Read(tx,id);
                if (before.State.Race != "vampiro")
                    throw new InvalidDataException("Reloj de sangre fuera de raza.");
                int loss = (int)Math.Min(before.State.Blood,minutes);
                if (loss > 0)
                {
                    Run(tx,"UPDATE profile SET blood=blood-$1,revision=revision+1 WHERE account_id=$0",id,loss);
                    Run(tx,"INSERT INTO mutation(operation_id,account_id,kind,created_utc,revision) VALUES($0,$1,'blood_decay',$2,$3)",
                        Guid.NewGuid().ToString("N"),id,sample.Utc,checked(before.Revision+1));
                }
            }
        }
        var current = Read(tx, id);
        tx.Commit();
        return current;
    }

    // Un cambio de recurso consume revisión; guardar solo tiempo no la consume.
    public Receipt Apply(Visit visit, Change change, long utc)
    {
        Check(visit);
        var id = visit.Owner.Id;
        var next = change.Next;
        if (change.OperationId == Guid.Empty || !Code(change.Kind) || change.ExpectedRevision < 0 ||
            utc < 0 || !Code(next.Race) || !Code(next.Stage) || next.Attributes.Count > 128 ||
            next.Abilities.Count > 256 || next.Attributes.Keys.Any(x=>!Code(x)) ||
            next.Abilities.Keys.Any(x=>!Code(x)))
            throw new InvalidDataException("Cambio de perfil inválido.");
        var operation = change.OperationId.ToString("N");
        var digest = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(change)));
        using var tx = Connection.BeginTransaction();
        using (var cmd = Command(tx, """
            SELECT 1 FROM progress WHERE account_id=$0 AND registered=$1 AND visit_key=$2
            """, id, visit.Owner.Registered, visit.Key.ToString("N")))
        {
            if (cmd.ExecuteScalar() == null) throw new InvalidDataException("Visita caducada.");
        }
        using (var cmd = Command(tx, "SELECT account_id,digest FROM mutation WHERE operation_id=$0", operation))
        using (var row = cmd.ExecuteReader())
        {
            if (row.Read())
            {
                var same = row.GetInt64(0) == id && !row.IsDBNull(1) && digest == row.GetString(1);
                row.Close();
                return new(same ? Commit.Duplicate : Commit.Conflict, Read(tx, id));
            }
        }

        using (var cmd = Command(tx, """
            UPDATE profile SET race=$1,stage=$2,xp=$3,blood=$4,revision=revision+1
            WHERE account_id=$0 AND revision=$5
            """, id, next.Race, next.Stage, next.Xp, next.Blood, change.ExpectedRevision))
        {
            if (cmd.ExecuteNonQuery() != 1) return new(Commit.Conflict, Read(tx,id));
        }
        Run(tx, """
            UPDATE progress SET level=$1,free_points=$2,determination=$3,seen_utc=max(seen_utc,$4),
                evolution_branch=$5,kills_total=$6,elite_kills=$7,boss_kills=$8,miniboss_kills=$9,mission_flags=$10,absorbed_hp=$11,blood_moons=$12,lunar_nights=$13,genetic_quality=$14
            WHERE account_id=$0
            """, id,next.Level,next.FreePoints,next.Determination,utc,next.Evolution.Branch,next.Evolution.Kills,
                next.Evolution.Elites,next.Evolution.Bosses,next.Evolution.Minibosses,next.Evolution.Missions,next.Evolution.AbsorbedHp,next.Evolution.BloodMoons,next.Evolution.LunarNights,next.Evolution.GeneticQuality);
        Run(tx, "DELETE FROM attribute WHERE account_id=$0",id);
        foreach (var (code,points) in next.Attributes)
            Run(tx, "INSERT INTO attribute(account_id,code,points) VALUES($0,$1,$2)",id,code,points);
        Run(tx, "DELETE FROM ability WHERE account_id=$0", id);
        foreach (var (code,skill) in next.Abilities)
            Run(tx, "INSERT INTO ability(account_id,code,rank,ready_utc) VALUES($0,$1,$2,$3)",id,code,skill.Rank,skill.ReadyUtc);
        Run(tx, """
            INSERT INTO mutation(operation_id,account_id,kind,created_utc,revision,digest)
            VALUES($0,$1,$2,$3,$4,$5)
            """, operation,id,change.Kind,utc,checked(change.ExpectedRevision+1),digest);
        var result = Read(tx,id);
        tx.Commit();
        return new(Commit.Saved,result);
    }

    private static bool Code(string s) => s != null && Regex.IsMatch(s, @"\A[a-z][a-z0-9_]{0,31}\z");

    private static Profile Read(SqliteTransaction tx,long id)
    {
        var stats = ImmutableSortedDictionary.CreateBuilder<string,int>(StringComparer.Ordinal);
        var skills = ImmutableSortedDictionary.CreateBuilder<string,Skill>(StringComparer.Ordinal);
        using (var cmd = Command(tx,"SELECT code,points FROM attribute WHERE account_id=$0",id))
        using (var rows = cmd.ExecuteReader())
            while (rows.Read()) stats.Add(rows.GetString(0),rows.GetInt32(1));
        using (var cmd = Command(tx,"SELECT code,rank,ready_utc FROM ability WHERE account_id=$0",id))
        using (var rows = cmd.ExecuteReader())
            while (rows.Read()) skills.Add(rows.GetString(0), new Skill(rows.GetInt32(1),rows.GetInt64(2)));
        using var query = Command(tx, """
            SELECT race,stage,xp,level,free_points,blood,determination,revision,created_utc,seen_utc,
                   visits,played_ms,alive_ms,visit_ms,visit_alive_ms,blood_clock_ms,visit_blood_ms,
                   evolution_branch,kills_total,elite_kills,boss_kills,miniboss_kills,mission_flags,absorbed_hp,blood_moons,lunar_nights,genetic_quality
            FROM profile JOIN progress USING(account_id) WHERE account_id=$0
            """,id);
        using var r = query.ExecuteReader();
        if (!r.Read()) throw new InvalidDataException("Faltan datos del perfil.");
        var state = new Progress(r.GetString(0),r.GetString(1),r.GetInt64(2),r.GetInt32(3),
            r.GetInt32(4),r.GetInt32(5),r.GetInt32(6),stats.ToImmutable(),skills.ToImmutable(),
            new EvolutionProgress(r.GetInt32(17),r.GetInt32(18),r.GetInt32(19),r.GetInt32(20),r.GetInt32(21),r.GetInt32(22),r.GetInt64(23),r.GetInt32(24),r.GetInt64(25),r.GetInt32(26)));
        return new(id,r.GetInt64(7),state,r.GetInt64(8),r.GetInt64(9),r.GetInt64(10),
            r.GetInt64(11),r.GetInt64(12),r.GetInt64(13),r.GetInt64(14),r.GetInt64(15),r.GetInt64(16));
    }
}
