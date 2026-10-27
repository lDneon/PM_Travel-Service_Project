using Microsoft.Extensions.Options;

namespace Auzigo.Data.Sqlite;

// Not bound or registered by Program.cs until provider activation is approved.
internal sealed class SqliteDatabaseOptions
{
    public string DatabasePath { get; set; } = string.Empty;
    public int CommandTimeoutSeconds { get; set; } = 5;

    internal string ValidateAndGetPath()
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(DatabasePath) || DatabasePath.Contains('\0') ||
            !Path.IsPathFullyQualified(DatabasePath))
            errors.Add("Sqlite:DatabasePath must be an absolute filesystem path.");
        if (CommandTimeoutSeconds is < 1 or > 30)
            errors.Add("Sqlite:CommandTimeoutSeconds must be between 1 and 30.");
        if (errors.Count != 0)
            throw new OptionsValidationException(nameof(SqliteDatabaseOptions), typeof(SqliteDatabaseOptions), errors);
        return Path.GetFullPath(DatabasePath);
    }
}
