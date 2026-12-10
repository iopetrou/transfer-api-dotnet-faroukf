using Microsoft.EntityFrameworkCore;
using TransferApi.Api.Domain;

namespace TransferApi.Api.Infrastructure.Persistence;

/// <inheritdoc cref="IAccountRepository"/>
public sealed class AccountRepository(BankDbContext context) : IAccountRepository
{
    public Task<Account?> FindAsync(string accountId, CancellationToken cancellationToken = default)
        => context.Accounts
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.AccountId == accountId, cancellationToken);

    public async Task<Account?> FindForUpdateAsync(
        string accountId,
        CancellationToken cancellationToken = default)
    {
        var accounts = await FindForUpdateAsync([accountId], cancellationToken);
        return accounts.Count == 0 ? null : accounts[0];
    }

    public async Task<IReadOnlyList<Account>> FindForUpdateAsync(
        IEnumerable<string> accountIds,
        CancellationToken cancellationToken = default)
    {
        var ordered = accountIds
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal)
            .ToArray();

        var accounts = new List<Account>(ordered.Length);

        // Deliberately one row at a time rather than a single WHERE ... IN: a set-based query lets
        // the planner choose the lock order, and two transfers acquiring the same pair of locks in
        // opposite orders is exactly how a deadlock forms. Sequential acquisition in sorted id
        // order gives every caller in the system the same order, so no cycle can exist.
        foreach (var accountId in ordered)
        {
            var account = await LockedReadAsync(accountId, cancellationToken);
            if (account is not null)
            {
                accounts.Add(account);
            }
        }

        return accounts;
    }

    private Task<Account?> LockedReadAsync(string accountId, CancellationToken cancellationToken)
    {
        var lockingSql = LockedReadSql;

        if (lockingSql is null)
        {
            // SQLite: the surrounding transaction already holds the database-wide write lock
            // (BEGIN IMMEDIATE — see EfUnitOfWork), which is strictly stronger than a row lock, so
            // a tracked read is all that is needed here.
            return context.Accounts.FirstOrDefaultAsync(a => a.AccountId == accountId, cancellationToken);
        }

        // Tracked on purpose: the entity returned here is the one the service mutates and
        // SaveChanges writes back, so it has to be in the change tracker.
        return context.Accounts
            .FromSqlRaw(lockingSql, accountId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// Provider-specific SQL that reads one account row while holding a write lock on it until the
    /// transaction resolves. <c>null</c> when the provider needs no hint because the transaction
    /// itself already serialises writers.
    /// </summary>
    private string? LockedReadSql => context.Database.ProviderName switch
    {
        "Microsoft.EntityFrameworkCore.SqlServer" =>
            "SELECT * FROM accounts WITH (UPDLOCK, ROWLOCK) WHERE account_id = {0}",

        "Npgsql.EntityFrameworkCore.PostgreSQL" or "Pomelo.EntityFrameworkCore.MySql" or "MySql.EntityFrameworkCore" =>
            "SELECT * FROM accounts WHERE account_id = {0} FOR UPDATE",

        _ => null
    };
}
