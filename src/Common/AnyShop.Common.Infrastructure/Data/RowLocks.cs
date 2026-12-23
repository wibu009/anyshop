using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AnyShop.Common.Infrastructure.Data;

/// <summary>
/// Row locks for repositories. LINQ cannot express them, so this is the one place that writes the SQL. Table and
/// column names come from the EF model.
/// </summary>
public static class RowLocks
{
    /// <summary>
    /// Locks rows until the transaction ends. Rows are locked in ID order, so two operations cannot deadlock
    /// (rule 3.5). Load the entities after this call: a new statement sees everything committed before the
    /// locks were granted.
    /// </summary>
    public static Task LockRowsAsync<T>(this AnyShopDbContext db, IReadOnlyCollection<Guid> ids, CancellationToken ct)
        where T : class => db.LockAsync<T>(ids, "FOR NO KEY UPDATE", ct);

    /// <summary>
    /// Keeps others from changing the rows until the transaction ends, but lets them take the same lock. Many
    /// sales can hold it on one cash shift, while closing the shift waits for all of them.
    /// </summary>
    public static Task ShareRowsAsync<T>(this AnyShopDbContext db, IReadOnlyCollection<Guid> ids, CancellationToken ct)
        where T : class => db.LockAsync<T>(ids, "FOR SHARE", ct);

    private static async Task LockAsync<T>(this AnyShopDbContext db, IReadOnlyCollection<Guid> ids, string strength, CancellationToken ct)
        where T : class
    {
        if (db.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException("Rows can only be locked inside a transaction.");
        }

        var entity = db.Model.FindEntityType(typeof(T))!;
        var table = entity.GetTableName();
        var key = entity.FindPrimaryKey()!.Properties.Single().GetColumnName();
#pragma warning disable EF1002 // The names come from the model, never from a request. The IDs are a parameter.
        await db.Database.ExecuteSqlRawAsync(
            $"SELECT 1 FROM {table} WHERE {key} = ANY(@ids) ORDER BY {key} {strength}",
            [new NpgsqlParameter("ids", ids.ToArray())], ct);
#pragma warning restore EF1002
    }
}
