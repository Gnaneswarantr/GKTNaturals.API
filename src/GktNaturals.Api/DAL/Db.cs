using System.Data;
using Microsoft.Data.SqlClient;

namespace GktNaturals.Api.DAL;

/// <summary>Creates SqlConnection instances for the configured SQL Server database.</summary>
public interface IDbConnectionFactory
{
    IDbConnection Create();
}

public sealed class SqlConnectionFactory(string connectionString) : IDbConnectionFactory
{
    private readonly string _connectionString = connectionString;

    public IDbConnection Create() => new SqlConnection(_connectionString);
}
