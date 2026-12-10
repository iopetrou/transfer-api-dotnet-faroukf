using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using TransferApi.Api.Domain;

namespace TransferApi.Tests.Support;

/// <summary>
/// Makes selected <c>SaveChanges</c> calls throw before anything reaches the database.
/// <para>
/// Some failures cannot be produced on demand against SQLite. A lost optimistic-concurrency race
/// is the main one, because the write transaction locks the whole database. Throwing from the
/// interceptor looks the same to the service as the real failure: <c>SaveChangesAsync</c> throws,
/// the open transaction holds nothing new, and the caller decides what happens next.
/// </para>
/// </summary>
public sealed class FaultInjector : SaveChangesInterceptor
{
    private readonly Lock gate = new();
    private Func<DbContext, bool> matches = _ => false;
    private Func<Exception> createFault = () => new InvalidOperationException();
    private int remaining;
    private int injected;

    /// <summary>How many faults have been thrown since the injector was last armed.</summary>
    public int Injected
    {
        get
        {
            lock (gate)
            {
                return injected;
            }
        }
    }

    /// <summary>
    /// The next <paramref name="times"/> saves that change an account balance fail as a lost
    /// optimistic-concurrency race. Omit <paramref name="times"/> to fail every one.
    /// </summary>
    public void FailBalanceUpdates(int times = int.MaxValue) =>
        Arm(
            times,
            context => context.ChangeTracker.Entries<Account>().Any(entry => entry.State == EntityState.Modified),
            () => new DbUpdateConcurrencyException(
                "Injected fault: the account row changed after it was read."));

    /// <summary>Every save that inserts a <see cref="TransferStatus.Failed"/> transaction fails.</summary>
    public void FailAuditWrites() =>
        Arm(
            int.MaxValue,
            context => context.ChangeTracker.Entries<Transaction>().Any(entry =>
                entry.State == EntityState.Added && entry.Entity.Status == TransferStatus.Failed),
            () => new DbUpdateException("Injected fault: the audit row could not be written."));

    /// <summary>Stops injecting faults.</summary>
    public void Reset() => Arm(0, _ => false, () => new InvalidOperationException());

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        ThrowIfArmed(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        ThrowIfArmed(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private void Arm(int times, Func<DbContext, bool> predicate, Func<Exception> fault)
    {
        lock (gate)
        {
            remaining = times;
            injected = 0;
            matches = predicate;
            createFault = fault;
        }
    }

    private void ThrowIfArmed(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        Exception? fault = null;

        lock (gate)
        {
            if (remaining > 0 && matches(context))
            {
                remaining--;
                injected++;
                fault = createFault();
            }
        }

        if (fault is not null)
        {
            throw fault;
        }
    }
}
