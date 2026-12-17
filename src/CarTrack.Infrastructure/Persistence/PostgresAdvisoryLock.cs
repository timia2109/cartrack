using System.Data;
using Npgsql;

namespace CarTrack.Infrastructure.Persistence;

public static class PostgresAdvisoryLock
{
    // The schema lock is shared by startup migrations and the catalog merge.
    public const long Schema = 0x436172547261636B;

    public static async Task AcquireAsync(
        NpgsqlConnection connection,
        long key,
        TimeSpan timeout,
        CancellationToken cancellationToken,
        string lockName = "schema")
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);

        try
        {
            await using var command = new NpgsqlCommand("SELECT pg_try_advisory_lock(@key)", connection);
            command.Parameters.AddWithValue("key", key);

            while (await command.ExecuteScalarAsync(deadline.Token) is not true)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(100), deadline.Token);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"Timed out waiting for the CarTrack database {lockName} lock.");
        }
    }

    // Always attempt release, even if acquisition was interrupted before the server's reply.
    public static async Task ReleaseAsync(NpgsqlConnection connection, long key)
    {
        if (connection.State != ConnectionState.Open)
        {
            NpgsqlConnection.ClearPool(connection);
            return;
        }

        try
        {
            await using var command = new NpgsqlCommand("SELECT pg_advisory_unlock(@key)", connection)
            {
                CommandTimeout = 5,
            };
            command.Parameters.AddWithValue("key", key);
            await command.ExecuteScalarAsync(CancellationToken.None);
        }
        catch (Exception)
        {
            // A session with an unconfirmed unlock must never return to the pool.
            NpgsqlConnection.ClearPool(connection);
            throw;
        }
    }
}
