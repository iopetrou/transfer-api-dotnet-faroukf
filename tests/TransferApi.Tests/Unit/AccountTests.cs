using TransferApi.Api.Domain;
using TransferApi.Api.Domain.Exceptions;

namespace TransferApi.Tests.Unit;

/// <summary>
/// The balance invariant, tested where it is enforced. Keeping the rule in the entity means it
/// cannot be bypassed by a caller that forgets to check first.
/// </summary>
public sealed class AccountTests
{
    private static readonly DateTime Now = new(2026, 9, 3, 12, 0, 0, DateTimeKind.Utc);

    private static Account ActiveAccount(decimal balance = 100.00m) =>
        Account.Create("ACC-001", "CUST-001", balance, "USD", AccountStatus.Active, Now, Now);

    [Fact]
    public void Debit_reduces_the_balance_and_advances_the_concurrency_token()
    {
        var account = ActiveAccount(100.00m);
        var versionBefore = account.Version;

        account.Debit(30.00m, Now);

        Assert.Equal(70.00m, account.Balance);
        Assert.Equal(versionBefore + 1, account.Version);
        Assert.Equal(Now, account.UpdatedAt);
    }

    [Fact]
    public void Debit_of_the_whole_balance_is_allowed()
    {
        var account = ActiveAccount(100.00m);

        account.Debit(100.00m, Now);

        Assert.Equal(0.00m, account.Balance);
    }

    [Fact]
    public void Debit_beyond_the_balance_throws_and_changes_nothing()
    {
        var account = ActiveAccount(100.00m);
        var versionBefore = account.Version;

        var exception = Assert.Throws<InsufficientFundsException>(() => account.Debit(100.01m, Now));

        Assert.Equal(100.00m, exception.AvailableBalance);
        Assert.Equal(100.01m, exception.RequestedAmount);

        // A thrown debit must leave the entity untouched, or a caught exception would still have
        // corrupted the balance.
        Assert.Equal(100.00m, account.Balance);
        Assert.Equal(versionBefore, account.Version);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_non_positive_amount_is_a_programming_error_not_a_business_failure(decimal amount)
    {
        var account = ActiveAccount();

        // Validation rejects these at the edge, so reaching the entity means a bug — signalled with
        // an argument exception rather than a business exception a client could be shown.
        Assert.Throws<ArgumentOutOfRangeException>(() => account.Debit(amount, Now));
        Assert.Throws<ArgumentOutOfRangeException>(() => account.Credit(amount, Now));
    }

    [Fact]
    public void Credit_increases_the_balance()
    {
        var account = ActiveAccount(100.00m);

        account.Credit(0.01m, Now);

        Assert.Equal(100.01m, account.Balance);
    }

    [Theory]
    [InlineData(AccountStatus.Active, true)]
    [InlineData(AccountStatus.Suspended, false)]
    [InlineData(AccountStatus.Closed, false)]
    public void Only_an_active_account_reports_itself_as_active(AccountStatus status, bool expected)
    {
        var account = ActiveAccount();
        account.Status = status;

        Assert.Equal(expected, account.IsActive);
    }
}
