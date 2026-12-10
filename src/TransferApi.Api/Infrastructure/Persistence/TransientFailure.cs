using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace TransferApi.Api.Infrastructure.Persistence;

/// <summary>
/// Recognises the failures that mean "someone else got there first, try again" as opposed to
/// "this request is wrong". Retrying the first kind is correct; retrying the second is a bug.
/// </summary>
public static class TransientFailure
{
    private const int SqliteBusy = 5;
    private const int SqliteLocked = 6;

    public static bool IsConcurrencyConflict(Exception exception) => exception switch
    {
        // The optimistic-concurrency token did not match: another transaction changed the row
        // between our read and our write, so nothing was written.
        DbUpdateConcurrencyException => true,

        // Another connection held the write lock for longer than busy_timeout allowed.
        SqliteException { SqliteErrorCode: SqliteBusy or SqliteLocked } => true,

        // EF wraps provider errors, so the reason usually sits one level down. Capturing the inner
        // exception in the pattern is what makes it non-null to the compiler.
        DbUpdateException { InnerException: { } inner } => IsConcurrencyConflict(inner),

        _ => false
    };
}
