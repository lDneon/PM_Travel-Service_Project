using Microsoft.Data.Sqlite;

namespace Auzigo.Data.Sqlite;

internal static class SqliteSchemaCompatibility
{
    // Reference DB is disposable memory only. Approved scripts are embedded unchanged.
    // Lazy caches immutable metadata, never a shared SQLite connection.
    private static readonly Lazy<string[]> Expected = new(CreateReference);

    internal static void RequireSupportedVersion(string version)
    {
        if (!Version.TryParse(version, out var parsed) || parsed < new Version(3, 37, 0))
            throw new InvalidDataException("SQLite 3.37.0 or later is required.");
    }

    internal static string ReadResource(string name)
    {
        using var stream = typeof(SqliteSchemaCompatibility).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException("SQLite foundation resource is missing.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static string[] CreateReference()
    {
        using var reference = new SqliteConnection("Data Source=:memory:;Pooling=False;Foreign Keys=True");
        reference.Open();
        using var command = reference.CreateCommand();
        command.CommandText = "SELECT sqlite_version()";
        RequireSupportedVersion((string)command.ExecuteScalar()!);
        command.CommandText = "CREATE TABLE strict_probe (value INTEGER) STRICT";
        command.ExecuteNonQuery();
        command.CommandText = "INSERT INTO strict_probe VALUES ('not-an-integer')";
        try
        {
            command.ExecuteNonQuery();
            throw new InvalidDataException("SQLite STRICT enforcement is unavailable.");
        }
        catch (SqliteException error) when (error.SqliteExtendedErrorCode == 3091) { }
        command.CommandText = "DROP TABLE strict_probe";
        command.ExecuteNonQuery();
        command.CommandText = ReadResource("Auzigo.Sqlite.Schema.sql") + "\n" + ReadResource("Auzigo.Sqlite.Indexes.sql");
        command.ExecuteNonQuery();
        return ReadSchema(reference, default);
    }

    internal static void Verify(SqliteConnection connection, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT sqlite_version()";
        RequireSupportedVersion((string)command.ExecuteScalar()!);
        var expected = Expected.Value;
        cancellationToken.ThrowIfCancellationRequested();
        var actual = ReadSchema(connection, cancellationToken);
        if (!expected.SequenceEqual(actual, StringComparer.Ordinal))
            throw new InvalidDataException("SQLite schema does not match the approved foundation.");
    }

    private static string[] ReadSchema(SqliteConnection connection, CancellationToken cancellationToken)
    {
        using var command = connection.CreateCommand();
        // No writes/repairs, and no data scan. Includes indexes, triggers and views;
        // extra objects are incompatible with this intentionally exact deployment gate.
        command.CommandText = "SELECT type, name, tbl_name, sql FROM sqlite_schema WHERE name NOT GLOB 'sqlite_*' ORDER BY type COLLATE BINARY, name COLLATE BINARY";
        using var reader = command.ExecuteReader();
        var entries = new List<string>();
        while (reader.Read())
        {
            cancellationToken.ThrowIfCancellationRequested();
            entries.Add(string.Join('\0', Enumerable.Range(0, 4).Select(i => reader.IsDBNull(i) ? "" : reader.GetString(i))));
        }
        return entries.ToArray();
    }
}
