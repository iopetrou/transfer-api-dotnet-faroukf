using Microsoft.EntityFrameworkCore;
using TransferApi.Api.Domain;

namespace TransferApi.Api.Infrastructure.Persistence;

/// <summary>
/// Creates the schema and loads the exercise's six test accounts at startup.
/// <para>
/// <see cref="DbContext.Database"/>'s <c>EnsureCreated</c> is used rather than migrations because
/// this database is disposable dev/test state rebuilt on every run, so there is no history to
/// migrate. A deployed instance would swap this for <c>Database.MigrateAsync()</c> plus a checked-in
/// migration; the model, including the check constraints, is already the single source of truth for
/// either path.
/// </para>
/// </summary>
public sealed class DatabaseInitializer(
    BankDbContext context,
    TimeProvider timeProvider,
    ILogger<DatabaseInitializer> logger)
{
    public async Task InitializeAsync(bool resetExisting, CancellationToken cancellationToken = default)
    {
        if (resetExisting)
        {
            logger.LogInformation("Resetting the bank database.");
            await context.Database.EnsureDeletedAsync(cancellationToken);
        }

        var created = await context.Database.EnsureCreatedAsync(cancellationToken);
        if (created)
        {
            logger.LogInformation("Bank schema created.");
        }

        if (await context.Accounts.AnyAsync(cancellationToken))
        {
            logger.LogInformation("Test accounts already present; skipping seed.");
            return;
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;
        context.Accounts.AddRange(SeedAccounts(now));
        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Seeded {Count} test accounts.", await context.Accounts.CountAsync(cancellationToken));
    }

    /// <summary>
    /// The six accounts from the exercise brief. Each one exists to make a specific rule testable,
    /// so the set is kept intact rather than trimmed.
    /// </summary>
    private static IEnumerable<Account> SeedAccounts(DateTime now) =>
    [
        // Normal testing.
        Account.Create("ACC-001", "CUST-001", 5_000.00m, "USD", AccountStatus.Active, now.AddMonths(-6), now),
        Account.Create("ACC-002", "CUST-002", 3_000.00m, "USD", AccountStatus.Active, now.AddMonths(-3), now),
        // High balance, useful as a source in concurrency tests.
        Account.Create("ACC-003", "CUST-003", 10_000.00m, "USD", AccountStatus.Active, now.AddYears(-1), now),
        // Exercises the account-status rule.
        Account.Create("ACC-004", "CUST-004", 500.00m, "USD", AccountStatus.Suspended, now.AddMonths(-1), now),
        // New account.
        Account.Create("ACC-005", "CUST-005", 2_000.00m, "USD", AccountStatus.Active, now, now),
        // Exercises the currency rule.
        Account.Create("ACC-006", "CUST-006", 4_000.00m, "EUR", AccountStatus.Active, now.AddMonths(-2), now)
    ];
}
