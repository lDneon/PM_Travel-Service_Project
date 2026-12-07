using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace Auzigo.Services;

public sealed record AccountUser(long UserId, string Username, string CreatedAt);

// Login accounts live in a small SQLite file of their own (App_Data/auzigo-users.db by default,
// or the path in Auth:UserDatabasePath). The reviewed flight database is opened read-only, so
// accounts cannot be written there yet. Passwords are stored as salted PBKDF2 hashes, never as text.
public sealed class UserStore
{
  private const int SaltSize = 16;
  private const int HashSize = 32;
  private const int Iterations = 100_000;
  private static readonly string DummyHash = Hash("auzigo-dummy-password");

  private readonly string dataPath;
  private readonly string connectionString;
  private readonly object initLock = new();
  private volatile bool initialized;

  public UserStore(IWebHostEnvironment environment, IConfiguration configuration)
  {
    var configured = configuration["Auth:UserDatabasePath"];
    dataPath = Path.GetFullPath(string.IsNullOrWhiteSpace(configured)
                                ? Path.Combine(environment.ContentRootPath, "App_Data", "auzigo-users.db")
                                : configured);
    connectionString = new SqliteConnectionStringBuilder { DataSource = dataPath, Pooling = false }.ToString();
  }

  public bool TryCreate(string? username, string? password, out string error)
  {
    username = (username ?? string.Empty).Trim();
    if (!IsValidUsername(username))
    {
      error = "Username must be 3-32 characters: letters, numbers, dot, dash or underscore.";
      return false;
    }
    if (string.IsNullOrEmpty(password) || password.Length < 8 || password.Length > 128)
    {
      error = "Password must be between 8 and 128 characters.";
      return false;
    }

    using var connection = Open();
    using var command = connection.CreateCommand();
    command.CommandText = "INSERT INTO LoginUser (Username, PasswordHash) VALUES ($username, $hash)";
    command.Parameters.AddWithValue("$username", username);
    command.Parameters.AddWithValue("$hash", Hash(password));
    try
    {
      command.ExecuteNonQuery();
    }
    catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
    {
      error = "That username is already taken.";
      return false;
    }
    error = string.Empty;
    return true;
  }

  public AccountUser? Validate(string? username, string? password)
  {
    if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password) || password.Length > 128)
      return null;

    using var connection = Open();
    using var command = connection.CreateCommand();
    command.CommandText = "SELECT UserId, Username, PasswordHash, CreatedAt FROM LoginUser WHERE Username = $username";
    command.Parameters.AddWithValue("$username", username.Trim());
    using var reader = command.ExecuteReader();
    if (!reader.Read())
    {
      Verify(password, DummyHash); // keep timing similar when the username does not exist
      return null;
    }
    if (!Verify(password, reader.GetString(2)))
      return null;
    return new AccountUser(reader.GetInt64(0), reader.GetString(1), reader.GetString(3));
  }

  private static bool IsValidUsername(string username) =>
    username.Length is >= 3 and <= 32 &&
    username.All(c => (c is >= 'a' and <= 'z') || (c is >= 'A' and <= 'Z') || (c is >= '0' and <= '9') || c is '.' or '-' or '_');

  private SqliteConnection Open()
  {
    EnsureCreated();
    var connection = new SqliteConnection(connectionString);
    connection.Open();
    return connection;
  }

  private void EnsureCreated()
  {
    if (initialized) return;
    lock (initLock)
    {
      if (initialized) return;
      Directory.CreateDirectory(Path.GetDirectoryName(dataPath)!);
      using var connection = new SqliteConnection(connectionString);
      connection.Open();
      using var command = connection.CreateCommand();
      command.CommandText = @"CREATE TABLE IF NOT EXISTS LoginUser (
      UserId INTEGER PRIMARY KEY AUTOINCREMENT,
      Username TEXT NOT NULL COLLATE NOCASE UNIQUE,
      PasswordHash TEXT NOT NULL,
      CreatedAt TEXT NOT NULL DEFAULT (strftime('%Y-%m-%d %H:%M:%S', 'now'))
      )";
      command.ExecuteNonQuery();
      initialized = true;
    }
  }

  private static string Hash(string password)
  {
    var salt = RandomNumberGenerator.GetBytes(SaltSize);
    var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);
    return $"v1.{Iterations}.{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
  }

  private static bool Verify(string password, string stored)
  {
    var parts = stored.Split('.');
    if (parts.Length != 4 || parts[0] != "v1" || !int.TryParse(parts[1], out var iterations) || iterations < 1)
      return false;
    byte[] salt, expected;
    try
    {
      salt = Convert.FromBase64String(parts[2]);
      expected = Convert.FromBase64String(parts[3]);
    }
    catch (FormatException)
    {
      return false;
    }
    var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
    return CryptographicOperations.FixedTimeEquals(actual, expected);
  }
}
