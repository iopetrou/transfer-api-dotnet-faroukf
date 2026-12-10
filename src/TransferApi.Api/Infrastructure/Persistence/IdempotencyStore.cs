using Microsoft.EntityFrameworkCore;
using TransferApi.Api.Domain;

namespace TransferApi.Api.Infrastructure.Persistence;

public interface IIdempotencyStore
{
    Task<IdempotencyRecord?> FindAsync(string idempotencyKey, CancellationToken cancellationToken = default);

    void Add(IdempotencyRecord record);
}

/// <inheritdoc cref="IIdempotencyStore"/>
public sealed class IdempotencyStore(BankDbContext context) : IIdempotencyStore
{
    public Task<IdempotencyRecord?> FindAsync(
        string idempotencyKey,
        CancellationToken cancellationToken = default)
        => context.IdempotencyRecords
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.IdempotencyKey == idempotencyKey, cancellationToken);

    /// <summary>
    /// Stages an insert. Nothing hits the database until <see cref="IUnitOfWork.SaveChangesAsync"/>.
    /// </summary>
    public void Add(IdempotencyRecord record) => context.IdempotencyRecords.Add(record);
}
