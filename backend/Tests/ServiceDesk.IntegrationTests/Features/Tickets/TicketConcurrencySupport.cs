using System.Diagnostics;
using Npgsql;
using Xunit;

namespace ServiceDesk.IntegrationTests.Features.Tickets;

internal static class TicketConcurrencySupport
{
    internal static async Task<int> LockTicketAsync(NpgsqlConnection connection, NpgsqlTransaction transaction, long ticketId)
    {
        await using var rowLock = new NpgsqlCommand("SELECT \"Id\" FROM \"Tickets\" WHERE \"Id\" = @id FOR UPDATE", connection, transaction);
        rowLock.Parameters.AddWithValue("id", ticketId);
        Assert.NotNull(await rowLock.ExecuteScalarAsync());
        await using var pidCommand = new NpgsqlCommand("SELECT pg_backend_pid()", connection, transaction);
        return (int)(await pidCommand.ExecuteScalarAsync())!;
    }

    internal static async Task WaitForBlockedTransactionsAsync(string connectionString, int blockerPid, int expected)
    {
        await using var observer = new NpgsqlConnection(connectionString);
        await observer.OpenAsync();
        // The second transaction may wait on the first waiter rather than
        // directly on the held row lock; follow the full blocking chain.
        await using var countWaiting = new NpgsqlCommand("""
            WITH RECURSIVE blocked(pid) AS (
                SELECT pid FROM pg_stat_activity WHERE @blocker = ANY(pg_blocking_pids(pid))
                UNION
                SELECT activity.pid FROM pg_stat_activity AS activity
                JOIN blocked AS previous ON previous.pid = ANY(pg_blocking_pids(activity.pid))
            )
            SELECT COUNT(*) FROM blocked
            """, observer);
        countWaiting.Parameters.AddWithValue("blocker", blockerPid);
        var timer = Stopwatch.StartNew();
        long waiting = 0;
        while (timer.Elapsed < TimeSpan.FromSeconds(10))
        {
            waiting = (long)(await countWaiting.ExecuteScalarAsync())!;
            if (waiting >= expected) return;
            await Task.Delay(50);
        }
        Assert.Fail($"Expected {expected} concurrent transactions blocked by PostgreSQL backend {blockerPid}; observed {waiting}.");
    }
}
