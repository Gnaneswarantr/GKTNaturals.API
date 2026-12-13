using Dapper;
using Microsoft.Data.SqlClient;

namespace GktNaturals.Api.Database;

/// <summary>Creates the database, applies the schema script and seeds demo data when empty.</summary>
public static class DatabaseInitializer
{
    public static async Task InitializeAsync(string connectionString, bool seed, ILogger logger, CancellationToken ct = default)
    {
        var builder = new SqlConnectionStringBuilder(connectionString);
        var database = builder.InitialCatalog;
        if (string.IsNullOrWhiteSpace(database))
        {
            throw new InvalidOperationException("ConnectionStrings:DefaultConnection must include a database name.");
        }

        var masterBuilder = new SqlConnectionStringBuilder(connectionString) { InitialCatalog = "master" };
        await using (var master = new SqlConnection(masterBuilder.ConnectionString))
        {
            await master.OpenAsync(ct);
            var exists = await master.ExecuteScalarAsync<int>(
                "SELECT CASE WHEN DB_ID(@name) IS NULL THEN 0 ELSE 1 END", new { name = database });
            if (exists == 0)
            {
                var safeName = database.Replace("]", "]]");
                await master.ExecuteAsync($"CREATE DATABASE [{safeName}]");
                logger.LogInformation("Created database {Database}.", database);
            }
        }

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);

        var schema = await ReadSchemaAsync(ct);
        await connection.ExecuteAsync(schema);

        if (seed && await connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.Users") == 0)
        {
            await SeedData.SeedAsync(connection);
            logger.LogInformation("Seeded demo data.");
        }
    }

    private static async Task<string> ReadSchemaAsync(CancellationToken ct)
    {
        var assembly = typeof(DatabaseInitializer).Assembly;
        const string resourceName = "GktNaturals.Api.Database.Schema.sql";
        await using var stream = assembly.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Embedded resource {resourceName} was not found.");
        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync(ct);
    }
}
