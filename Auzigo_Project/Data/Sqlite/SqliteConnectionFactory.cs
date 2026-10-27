using Microsoft.Data.Sqlite;

namespace Auzigo.Data.Sqlite;

internal interface ISqliteConnectionFactory
{
    // Caller owns the returned connection and must dispose it within the operation.
    SqliteConnection Open(CancellationToken cancellationToken = default);
}

internal sealed class SqliteConnectionFactory : ISqliteConnectionFactory
{
    private readonly string connectionString;

    public SqliteConnectionFactory(SqliteDatabaseOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = options.ValidateAndGetPath(),
            Mode = SqliteOpenMode.ReadOnly,
            ForeignKeys = true,
            Pooling = false,
            Cache = SqliteCacheMode.Private,
            DefaultTimeout = options.CommandTimeoutSeconds
        }.ToString();
    }

    public SqliteConnection Open(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var connection = new SqliteConnection(connectionString);
        try
        {
            connection.Open();
            cancellationToken.ThrowIfCancellationRequested();
            using (var command = connection.CreateCommand())
            {
                command.CommandText = "PRAGMA foreign_keys";
                if (Convert.ToInt64(command.ExecuteScalar()) != 1)
                    throw new InvalidDataException("SQLite foreign-key enforcement is unavailable.");
            }
            SqliteSchemaCompatibility.Verify(connection, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            return connection;
        }
        catch
        {
            connection.Dispose();
            // A cancellation arriving during synchronous SQLite work wins over a lock error.
            cancellationToken.ThrowIfCancellationRequested();
            throw;
        }
    }
}
