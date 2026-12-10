using TransferApi.Api.Domain.Exceptions;

namespace TransferApi.Api.Domain;

/// <summary>
/// A bank account. Balances are <see cref="decimal"/> throughout — never
/// <c>double</c>/<c>float</c> — and are persisted as integer minor units
/// (see <c>DecimalToCentsConverter</c>) so no rounding can leak in at the storage layer.
/// </summary>
public class Account
{
    public required string AccountId { get; init; }

    public required string CustomerId { get; init; }

    /// <summary>Current available balance. Mutated only through <see cref="Debit"/>/<see cref="Credit"/>.</summary>
    public decimal Balance { get; private set; }

    public required string Currency { get; init; }

    public AccountStatus Status { get; set; }

    public DateTime CreatedAt { get; init; }

    public DateTime UpdatedAt { get; private set; }

    /// <summary>
    /// Optimistic-concurrency token. Incremented on every balance change; EF Core adds it to the
    /// <c>WHERE</c> clause of the <c>UPDATE</c>, so a lost update surfaces as <see cref="Microsoft.EntityFrameworkCore.DbUpdateConcurrencyException"/>
    /// instead of silently overwriting another transaction's work.
    /// </summary>
    public long Version { get; private set; }

    public bool IsActive => Status == AccountStatus.Active;

    /// <summary>Creates an account. Used by the seeder and by tests; EF materialises via the property setters.</summary>
    public static Account Create(
        string accountId,
        string customerId,
        decimal balance,
        string currency,
        AccountStatus status,
        DateTime createdAt,
        DateTime updatedAt) =>
        new()
        {
            AccountId = accountId,
            CustomerId = customerId,
            Balance = balance,
            Currency = currency,
            Status = status,
            CreatedAt = createdAt,
            UpdatedAt = updatedAt
        };

    /// <summary>
    /// Removes <paramref name="amount"/> from the balance.
    /// </summary>
    /// <exception cref="InsufficientFundsException">The balance would go negative.</exception>
    public void Debit(decimal amount, DateTime now)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);

        if (Balance < amount)
        {
            throw new InsufficientFundsException(AccountId, Balance, amount, Currency);
        }

        Balance -= amount;
        Touch(now);
    }

    /// <summary>Adds <paramref name="amount"/> to the balance.</summary>
    public void Credit(decimal amount, DateTime now)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);

        Balance += amount;
        Touch(now);
    }

    private void Touch(DateTime now)
    {
        UpdatedAt = now;
        Version++;
    }
}
