using System.Text.RegularExpressions;
using MySql.Data.MySqlClient;

[assembly: DoNotParallelize]

namespace OJunnySyS.Infrastructure.IntegrationTests;

[TestClass]
public sealed class IntegrationTestDatabase
{
    private static readonly object Sync = new();
    private static string? _testConnectionString;
    private static string? _adminConnectionString;
    private static string? _databaseName;

    public static string? GetConnectionString()
    {
        var configuredConnectionString = Environment.GetEnvironmentVariable("OJUNNYSYS_TEST_CONNECTION");
        if (string.IsNullOrWhiteSpace(configuredConnectionString)) return null;

        lock (Sync)
        {
            if (_testConnectionString is not null) return _testConnectionString;

            var configured = new MySqlConnectionStringBuilder(configuredConnectionString);
            if (!Regex.IsMatch(configured.Database,
                    "(?:^|[_-])(?:test|tests|integration)(?:$|[_-])|integrationtests$",
                    RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                throw new InvalidOperationException("OJUNNYSYS_TEST_CONNECTION debe apuntar a una base de datos cuyo nombre indique Test, Tests o Integration.");

            _databaseName = $"OJunnySyS_IT_{Guid.NewGuid():N}";
            var admin = new MySqlConnectionStringBuilder(configuredConnectionString) { Database = string.Empty };
            _adminConnectionString = admin.ConnectionString;
            using var connection = new MySqlConnection(_adminConnectionString);
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = $"CREATE DATABASE `{_databaseName}`";
            command.ExecuteNonQuery();

            configured.Database = _databaseName;
            _testConnectionString = configured.ConnectionString;
            return _testConnectionString;
        }
    }

    [AssemblyCleanup]
    public static void Cleanup()
    {
        lock (Sync)
        {
            if (_databaseName is null || _adminConnectionString is null) return;
            if (!Regex.IsMatch(_databaseName, "^OJunnySyS_IT_[0-9a-f]{32}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                throw new InvalidOperationException("El nombre del esquema de pruebas no coincide con el patrón generado por esta suite.");

            using var connection = new MySqlConnection(_adminConnectionString);
            connection.Open();
            using var command = connection.CreateCommand();
            // Dropping the full migrated schema can outlive the default timeout on Windows.
            command.CommandTimeout = Math.Max(command.CommandTimeout, 180);
            command.CommandText = $"DROP DATABASE IF EXISTS `{_databaseName}`";
            command.ExecuteNonQuery();
            _databaseName = null;
            _adminConnectionString = null;
            _testConnectionString = null;
        }
    }
}
