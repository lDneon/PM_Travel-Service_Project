using System.Diagnostics;
using System.Security.Cryptography;
using Auzigo.Data.Sqlite;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;
using Xunit.Abstractions;

namespace Auzigo.Tests;

public sealed class SqliteInfrastructureTests(ITestOutputHelper output) : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "auzigo-sqlite-" + Guid.NewGuid());
    private string DatabasePath => Path.Combine(directory, "foundation;test.sqlite");

    private SqliteConnectionFactory Factory(int timeout = 1) => new(new SqliteDatabaseOptions
    {
        DatabasePath = DatabasePath, CommandTimeoutSeconds = timeout
    });

    private SqliteConnection Writer()
    {
        Directory.CreateDirectory(directory);
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath, Pooling = false, ForeignKeys = true
        }.ToString());
        connection.Open();
        return connection;
    }

    private void Create(string? schema = null)
    {
        using var connection = Writer();
        Execute(connection, schema ?? SqliteSchemaCompatibility.ReadResource("Auzigo.Sqlite.Schema.sql"));
        Execute(connection, SqliteSchemaCompatibility.ReadResource("Auzigo.Sqlite.Indexes.sql"));
    }

    private static void Execute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand(); command.CommandText = sql; command.ExecuteNonQuery();
    }

    private static object? Scalar(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand(); command.CommandText = sql; return command.ExecuteScalar();
    }

    [Fact]
    public void ApprovedSchemaOpensReadOnlyWithStrictRuntimeAndNoFileChanges()
    {
        Create();
        var hash = SHA256.HashData(File.ReadAllBytes(DatabasePath));
        using (var connection = Factory().Open())
        {
            output.WriteLine("Native SQLite: " + Scalar(connection, "SELECT sqlite_version()"));
            Assert.Equal(14L, Scalar(connection, "SELECT count(*) FROM pragma_table_list WHERE schema='main' AND strict=1"));
            Assert.Equal(1L, Scalar(connection, "PRAGMA foreign_keys"));
            Assert.Equal(1, connection.DefaultTimeout);
            Assert.Equal(8, Assert.Throws<SqliteException>(() => Execute(connection,
                "INSERT INTO City(CityName,StateRegion,Country) VALUES('X','Y','US')")).SqliteErrorCode);
        }
        Assert.Equal(hash, SHA256.HashData(File.ReadAllBytes(DatabasePath)));
    }

    [Fact]
    public void RepeatedIndependentConnectionsRestoreForeignKeysAndDispose()
    {
        Create(); var factory = Factory();
        for (var i = 0; i < 5; i++)
        {
            using var first = factory.Open(); using var second = factory.Open();
            Assert.NotSame(first, second);
            Execute(first, "PRAGMA foreign_keys=OFF");
            Assert.Equal(1L, Scalar(second, "PRAGMA foreign_keys"));
            first.Dispose();
            Assert.Equal(System.Data.ConnectionState.Closed, first.State);
        }
        using var reopened = factory.Open();
        Assert.Equal(1L, Scalar(reopened, "PRAGMA foreign_keys"));
    }

    [Fact]
    public void MissingFileIsNeverCreatedAndCanBeRetried()
    {
        Directory.CreateDirectory(directory); var factory = Factory();
        for (var i = 0; i < 3; i++) Assert.Throws<SqliteException>(() => factory.Open());
        Assert.False(File.Exists(DatabasePath));
        Create(); using var connection = factory.Open();
        Assert.Equal(1L, Scalar(connection, "PRAGMA foreign_keys"));
    }

    [Theory]
    [InlineData("")][InlineData(" ")][InlineData("relative.db")][InlineData(":memory:")]
    [InlineData("file:database.sqlite")][InlineData("/invalid\0name")]
    public void InvalidPathFailsConfiguration(string path) => Assert.Throws<OptionsValidationException>(() =>
        new SqliteConnectionFactory(new SqliteDatabaseOptions { DatabasePath = path }));

    [Theory]
    [InlineData(-1)][InlineData(0)][InlineData(31)]
    public void UnboundedOrExcessiveTimeoutRejected(int seconds) => Assert.Throws<OptionsValidationException>(() => Factory(seconds));

    [Fact]
    public void ConfigurationIsSnapshottedAndPathCannotInjectConnectionOptions()
    {
        Create(); var options = new SqliteDatabaseOptions { DatabasePath = DatabasePath };
        var factory = new SqliteConnectionFactory(options);
        options.DatabasePath = "relative"; options.CommandTimeoutSeconds = 0;
        using var connection = factory.Open();
        var actual = new SqliteConnectionStringBuilder(connection.ConnectionString);
        Assert.Equal(DatabasePath, actual.DataSource); Assert.Equal(SqliteOpenMode.ReadOnly, actual.Mode);
        Assert.False(actual.Pooling); Assert.Equal(5, actual.DefaultTimeout);
    }

    [Theory]
    [InlineData("3.36.0")][InlineData("invalid")][InlineData("3.9.0")]
    public void UnsupportedRuntimeVersionRejected(string version) =>
        Assert.Throws<InvalidDataException>(() => SqliteSchemaCompatibility.RequireSupportedVersion(version));

    [Theory]
    [InlineData("3.37.0")][InlineData("3.53.4")]
    public void SupportedRuntimeVersionAccepted(string version) => SqliteSchemaCompatibility.RequireSupportedVersion(version);

    [Theory]
    [InlineData("DROP TABLE PreferredAirline")]
    [InlineData("DROP INDEX IX_PreferredAirline_Airline")]
    [InlineData("CREATE VIEW unexpected AS SELECT 1")]
    [InlineData("ALTER TABLE City ADD COLUMN unexpected TEXT")]
    public void MismatchedSchemaIsRejectedWithoutRepair(string mutation)
    {
        Create(); using (var writer = Writer()) Execute(writer, mutation);
        var hash = SHA256.HashData(File.ReadAllBytes(DatabasePath));
        for (var i = 0; i < 2; i++) Assert.Throws<InvalidDataException>(() => Factory().Open());
        Assert.Equal(hash, SHA256.HashData(File.ReadAllBytes(DatabasePath)));
        // Failed checks did not leak a reader lock.
        using var writable = Writer(); Execute(writable, "BEGIN EXCLUSIVE; ROLLBACK;");
    }

    [Fact]
    public void ChangedCheckConstraintIsRejected()
    {
        Create(SqliteSchemaCompatibility.ReadResource("Auzigo.Sqlite.Schema.sql")
            .Replace("MaxStops <= 4", "MaxStops <= 3"));
        Assert.Throws<InvalidDataException>(() => Factory().Open());
    }

    [Fact]
    public void CorruptDatabaseFailsWithoutModification()
    {
        Directory.CreateDirectory(directory); File.WriteAllText(DatabasePath, "not a SQLite database");
        Assert.Throws<SqliteException>(() => Factory().Open());
        Assert.Equal("not a SQLite database", File.ReadAllText(DatabasePath));
    }

    [Fact]
    public void PreCancellationDoesNotTouchMissingFile()
    {
        using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
        var error = Assert.Throws<OperationCanceledException>(() => Factory().Open(cancellation.Token));
        Assert.Equal(cancellation.Token, error.CancellationToken); Assert.False(File.Exists(DatabasePath));
    }

    [Theory]
    [InlineData(false)][InlineData(true)]
    public void ExclusiveLockTimesOutAndCancellationIsObservedAfterNativeWait(bool cancel)
    {
        Create(); using var writer = Writer(); Execute(writer, "BEGIN EXCLUSIVE");
        using var cancellation = new CancellationTokenSource();
        if (cancel) cancellation.CancelAfter(100);
        var watch = Stopwatch.StartNew();
        if (cancel)
        {
            var error = Assert.Throws<OperationCanceledException>(() => Factory().Open(cancellation.Token));
            Assert.Equal(cancellation.Token, error.CancellationToken);
        }
        else
            Assert.Equal(5, Assert.Throws<SqliteException>(() => Factory().Open()).SqliteErrorCode);
        watch.Stop(); output.WriteLine($"Lock wait cancel={cancel}: {watch.ElapsedMilliseconds} ms");
        Assert.InRange(watch.Elapsed.TotalSeconds, 0.8, 10);
        Execute(writer, "ROLLBACK");
        using var retry = Factory().Open(); Assert.Equal(1L, Scalar(retry, "PRAGMA foreign_keys"));
    }

    [Fact]
    public async Task ProviderCancelIsNoOpAndAsyncExecutionIsSynchronous()
    {
        using var connection = new SqliteConnection("Data Source=:memory:;Pooling=False"); connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT 42"; command.Cancel();
        var task = command.ExecuteScalarAsync();
        Assert.True(task.IsCompletedSuccessfully); Assert.Equal(42L, await task);
        output.WriteLine("Cancel before execution did not cancel; ExecuteScalarAsync completed synchronously.");
    }

    [Fact]
    public void EmptyDatabaseAndDirectoryAreRejected()
    {
        using (var writer = Writer()) { }
        Assert.Throws<InvalidDataException>(() => Factory().Open());
        var directoryFactory = new SqliteConnectionFactory(new SqliteDatabaseOptions { DatabasePath = directory });
        Assert.Throws<SqliteException>(() => directoryFactory.Open());
    }

    [Fact]
    public void DroppingStrictOrChangingForeignKeyActionIsRejected()
    {
        var schema = SqliteSchemaCompatibility.ReadResource("Auzigo.Sqlite.Schema.sql");
        Create(schema.Replace("ON DELETE CASCADE", "ON DELETE NO ACTION").Replace(") STRICT;", ");"));
        Assert.Throws<InvalidDataException>(() => Factory().Open());
    }

    [Fact]
    public void SchemaCheckReadsNoSeedDataAndDoesNotRepairOrphans()
    {
        Create();
        using (var writer = Writer())
            Execute(writer, "PRAGMA foreign_keys=OFF; INSERT INTO PreferredAirline VALUES(100,200);");
        using var connection = Factory().Open();
        using var command = connection.CreateCommand(); command.CommandText = "PRAGMA foreign_key_check";
        using var reader = command.ExecuteReader();
        Assert.True(reader.Read()); // Schema compatibility is not deployment data integrity.
    }

    public void Dispose()
    {
        if (Directory.Exists(directory)) Directory.Delete(directory, true);
    }
}
