using Npgsql;

namespace AnyShop.IntegrationTests.Abstractions;

/// <summary>A new, empty database on the server in ANYSHOP_TEST_DB, dropped after use.</summary>
public sealed class TestDatabase : IAsyncDisposable
{
    private const string Variable = "ANYSHOP_TEST_DB";
    private readonly string _serverConnectionString;
    private readonly string _name = $"anyshop_test_{Guid.NewGuid():N}";

    private TestDatabase(string serverConnectionString)
    {
        _serverConnectionString = serverConnectionString;
        ConnectionString = new NpgsqlConnectionStringBuilder(serverConnectionString)
        {
            Database = _name, MaxPoolSize = 40, IncludeErrorDetail = true,
        }.ConnectionString;
    }

    public string ConnectionString { get; }

    public static async Task<TestDatabase> CreateAsync()
    {
        var server = Environment.GetEnvironmentVariable(Variable);
        if (string.IsNullOrWhiteSpace(server))
        {
            throw new InvalidOperationException(
                $"Set {Variable} to a PostgreSQL connection string whose user may create databases. See README.md.");
        }

        var database = new TestDatabase(server);
        await ExecuteAsync(server, $"CREATE DATABASE {database._name}");
        return database;
    }

    public Task ExecuteAsync(string sql) => ExecuteAsync(ConnectionString, sql);

    public async Task<T> QueryAsync<T>(string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return (T)(await command.ExecuteScalarAsync())!;
    }

    /// <summary>
    /// Holds a lock, starts all requests, waits until PostgreSQL reports that every one of them is waiting
    /// for a lock, and only then lets them go. This makes the requests overlap on every run, not by luck.
    /// </summary>
    public Task<T[]> OverlapAsync<T>(string lockSql, params Func<Task<T>>[] requests) => OverlapAsync(lockSql, inOrder: false, requests);

    /// <summary>The same, but the requests queue up for the lock one after another, so the first one also gets it first.</summary>
    public Task<T[]> OverlapInOrderAsync<T>(string lockSql, params Func<Task<T>>[] requests) => OverlapAsync(lockSql, inOrder: true, requests);

    private async Task<T[]> OverlapAsync<T>(string lockSql, bool inOrder, Func<Task<T>>[] requests)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using (var command = new NpgsqlCommand(lockSql, connection, transaction))
        {
            await command.ExecuteNonQueryAsync();
        }

        var running = new List<Task<T>>();
        foreach (var request in requests)
        {
            running.Add(Task.Run(request));
            if (inOrder)
            {
                await WaitForAsync(running.Count);
            }
        }

        await WaitForAsync(running.Count);
        await transaction.CommitAsync();
        return await Task.WhenAll(running);

        async Task WaitForAsync(int count)
        {
            var deadline = DateTime.UtcNow.AddSeconds(20);
            while (await QueryAsync<long>(
                "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'") < count)
            {
                Assert.True(DateTime.UtcNow < deadline, "The requests did not all wait for the lock, so they would not overlap.");
                await Task.Delay(20);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await using (var connection = new NpgsqlConnection(ConnectionString))
        {
            NpgsqlConnection.ClearPool(connection);
        }

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await ExecuteAsync(_serverConnectionString, $"DROP DATABASE IF EXISTS {_name} WITH (FORCE)");
                return;
            }
            catch (PostgresException e) when (e.SqlState == PostgresErrorCodes.InsufficientPrivilege && attempt < 20)
            {
                // PostgreSQL is vacuuming the database at this moment, and only a superuser could stop that.
                await Task.Delay(250);
            }
        }
    }

    private static async Task ExecuteAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
