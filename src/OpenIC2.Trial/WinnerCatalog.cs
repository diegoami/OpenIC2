using System.Reflection;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace OpenIC2.Trial;

internal sealed record Winner(long Id, string Revision, string Nation, long Seed, int Turn, int Towns,
    string Fingerprint, TrialProfile Profile);

internal sealed class WinnerCatalog : IDisposable
{
    public static string Revision => typeof(WinnerCatalog).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;

    private readonly SqliteConnection connection;

    public WinnerCatalog(string path, bool write = false)
    {
        connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = write ? SqliteOpenMode.ReadWriteCreate : SqliteOpenMode.ReadOnly,
        }.ToString());
        try
        {
            connection.Open();
            if (!write) return;
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS winners (
                    id INTEGER PRIMARY KEY,
                    revision TEXT NOT NULL,
                    nation TEXT NOT NULL,
                    seed INTEGER NOT NULL,
                    turn INTEGER NOT NULL,
                    towns INTEGER NOT NULL,
                    fingerprint TEXT NOT NULL,
                    profile TEXT NOT NULL,
                    UNIQUE (nation, seed, revision, profile, fingerprint)
                )
                """;
            command.ExecuteNonQuery();
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    public void Add(string nation, long seed, int turn, int towns, string fingerprint, TrialProfile profile)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO winners (revision, nation, seed, turn, towns, fingerprint, profile)
            VALUES ($revision, $nation, $seed, $turn, $towns, $fingerprint, $profile)
            ON CONFLICT (nation, seed, revision, profile, fingerprint) DO NOTHING
            """;
        command.Parameters.AddWithValue("$revision", Revision);
        command.Parameters.AddWithValue("$nation", nation);
        command.Parameters.AddWithValue("$seed", seed);
        command.Parameters.AddWithValue("$turn", turn);
        command.Parameters.AddWithValue("$towns", towns);
        command.Parameters.AddWithValue("$fingerprint", fingerprint);
        command.Parameters.AddWithValue("$profile", JsonSerializer.Serialize(profile));
        command.ExecuteNonQuery();
    }

    public Winner Get(long id)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, revision, nation, seed, turn, towns, fingerprint, profile FROM winners WHERE id = $id";
        command.Parameters.AddWithValue("$id", id);
        using var reader = command.ExecuteReader();
        return reader.Read() ? Read(reader) : throw new ArgumentException($"No winner has ID {id}.");
    }

    public IEnumerable<Winner> List(string? nation, long firstSeed, long lastSeed)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, revision, nation, seed, turn, towns, fingerprint, profile FROM winners
            WHERE ($nation IS NULL OR nation = $nation) AND seed BETWEEN $first AND $last
            ORDER BY nation, seed, turn, id
            """;
        command.Parameters.AddWithValue("$nation", (object?)nation ?? DBNull.Value);
        command.Parameters.AddWithValue("$first", firstSeed);
        command.Parameters.AddWithValue("$last", lastSeed);
        using var reader = command.ExecuteReader();
        while (reader.Read()) yield return Read(reader);
    }

    private static Winner Read(SqliteDataReader row) => new(row.GetInt64(0), row.GetString(1),
        row.GetString(2), row.GetInt64(3), row.GetInt32(4), row.GetInt32(5), row.GetString(6),
        JsonSerializer.Deserialize<TrialProfile>(row.GetString(7)) ?? throw new InvalidDataException("A winner has no profile."));

    public void Dispose() => connection.Dispose();
}
