using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using TransferApi.Api.Infrastructure.Persistence;

namespace TransferApi.Tests.Support;

/// <summary>
/// Boots the real application — real controllers, real EF Core, real SQLite, real transactions —
/// against a private database file.
/// <para>
/// Nothing is stubbed. That is deliberate: the behaviour this API is judged on (atomicity,
/// row locking, idempotency under races) lives in the interaction between the service, EF Core and
/// the database engine, and a suite built on mocks would assert that the mocks were called rather
/// than that money cannot be created or destroyed.
/// </para>
/// </summary>
public sealed class TransferApiFactory : WebApplicationFactory<Program>
{
    private readonly string databasePath = Path.Combine(
        Path.GetTempPath(),
        "transfer-api-tests",
        $"{Guid.NewGuid():N}.sqlite");

    /// <summary>Makes chosen <c>SaveChanges</c> calls fail, to exercise retry and audit paths.</summary>
    public FaultInjector Faults { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureServices(services =>
        {
            // Point the app at this instance's own database file. Registrations added here run
            // after the app's own, so removing the existing options first is what makes the
            // replacement stick.
            services.RemoveAll<DbContextOptions<BankDbContext>>();
            services.RemoveAll<DbContextOptions>();
            services.RemoveAll<BankDbContext>();

            Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);

            // Pooling off, unlike production. A pooled SQLite connection keeps the underlying
            // handle (and the file) open after the host is disposed, and the only way to release
            // it is SqliteConnection.ClearAllPools() — which is process-global and would dispose
            // the handles of every other test class running in parallel. Opting this connection
            // string out keeps teardown local to the instance that owns it.
            services.AddDbContext<BankDbContext>(options => options
                .UseSqlite($"Data Source={databasePath};Pooling=False")
                .AddInterceptors(new SqlitePragmaInterceptor(), Faults));
        });
    }

    /// <summary>
    /// Runs <paramref name="action"/> against a fresh scope, the way a request would see the
    /// database. Used by tests to read state directly rather than trusting the API's own output.
    /// </summary>
    public async Task<T> QueryAsync<T>(Func<BankDbContext, Task<T>> action)
    {
        await using var scope = Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<BankDbContext>();
        return await action(context);
    }

    public Task<decimal> BalanceOfAsync(string accountId) =>
        QueryAsync(async context => (await context.Accounts
            .AsNoTracking()
            .SingleAsync(a => a.AccountId == accountId)).Balance);

    /// <summary>Sum of every account balance — the invariant a transfer must never change.</summary>
    public Task<decimal> TotalMoneyInSystemAsync() =>
        QueryAsync(async context => (await context.Accounts.AsNoTracking().ToListAsync())
            .Sum(account => account.Balance));

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        if (!disposing)
        {
            return;
        }

        // WAL mode keeps sidecar files next to the database; all three go.
        //
        // Best-effort by design. SQLite checkpoints and removes the -wal/-shm files itself as the
        // last connection closes, so a delete here can race it and fail. Cleanup runs during
        // teardown, where a thrown exception is attributed to whichever test just passed — so a
        // leftover file in the temp directory must never be allowed to fail a run.
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            try
            {
                File.Delete(databasePath + suffix);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
            }
        }
    }
}
