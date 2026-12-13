using Dapper;
using GktNaturals.Api.DAL.Models;
using GktNaturals.Api.Domain;

namespace GktNaturals.Api.DAL.Repositories;

public sealed class SettingsRepository(IDbConnectionFactory factory) : ISettingsRepository
{
    public async Task<Dictionary<string, string>> GetAllAsync(CancellationToken ct = default)
    {
        using var conn = factory.Create();
        var rows = await conn.QueryAsync<StoreSetting>("SELECT [Key], Value FROM dbo.StoreSettings");
        return rows.ToDictionary(r => r.Key, r => r.Value);
    }

    public async Task SaveAsync(IReadOnlyDictionary<string, string> values, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        conn.Open();
        using var tx = conn.BeginTransaction();

        foreach (var pair in values)
        {
            if (string.IsNullOrWhiteSpace(pair.Key)) continue;
            await conn.ExecuteAsync(
                """
                IF EXISTS (SELECT 1 FROM dbo.StoreSettings WHERE [Key] = @key)
                    UPDATE dbo.StoreSettings SET Value = @value WHERE [Key] = @key
                ELSE
                    INSERT INTO dbo.StoreSettings ([Key], Value) VALUES (@key, @value)
                """, new { key = pair.Key.Trim(), value = pair.Value ?? string.Empty }, tx);
        }

        tx.Commit();
    }

    public async Task AddAuditAsync(AuditLog log, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        await conn.ExecuteAsync(
            """
            INSERT INTO dbo.AuditLogs (UserId, Action, Entity, EntityId, Details, CreatedAt)
            VALUES (@UserId, @Action, @Entity, @EntityId, @Details, @CreatedAt)
            """, log);
    }

    public async Task<PagedRows<AuditLog>> ListAuditAsync(int page, int pageSize, CancellationToken ct = default)
    {
        using var conn = factory.Create();
        var total = await conn.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM dbo.AuditLogs");
        var rows = (await conn.QueryAsync<AuditLog>(
            """
            SELECT a.Id, a.UserId, a.Action, a.Entity, a.EntityId, a.Details, a.CreatedAt,
                   u.FullName AS UserName
            FROM dbo.AuditLogs a
            LEFT JOIN dbo.Users u ON u.Id = a.UserId
            ORDER BY a.CreatedAt DESC
            OFFSET @offset ROWS FETCH NEXT @pageSize ROWS ONLY
            """, new { offset = (page - 1) * pageSize, pageSize })).ToList();

        return new PagedRows<AuditLog>(rows, total);
    }
}
