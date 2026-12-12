namespace WalletLedger.Domain.Tests;

public class HoldLifecycleTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly Account source = Account.OpenForUser(Guid.NewGuid(), Currency.Usd);
    private readonly Account destination = Account.OpenForUser(Guid.NewGuid(), Currency.Usd);
    private readonly Account hold = Account.OpenSystem(AccountKind.SystemHold, Currency.Usd);

    public HoldLifecycleTests()
    {
        source.Apply(Usd(10_000));
    }

    [Fact]
    public void Hold_MovesFundsFromSourceToHoldAccount()
    {
        PostHold(3_000);

        Assert.Equal(7_000, source.BalanceMinorUnits);
        Assert.Equal(3_000, hold.BalanceMinorUnits);
        Assert.Equal(0, destination.BalanceMinorUnits);
    }

    [Fact]
    public void Release_MovesHeldFundsToDestination()
    {
        PostHold(3_000);

        PostRelease(3_000);

        Assert.Equal(7_000, source.BalanceMinorUnits);
        Assert.Equal(0, hold.BalanceMinorUnits);
        Assert.Equal(3_000, destination.BalanceMinorUnits);
    }

    [Fact]
    public void ReversingTheHold_ReturnsFundsToSource()
    {
        var holdTransaction = PostHold(3_000);

        Apply(holdTransaction.CreateReversal(Now.AddMinutes(5)));

        Assert.Equal(10_000, source.BalanceMinorUnits);
        Assert.Equal(0, hold.BalanceMinorUnits);
    }

    [Fact]
    public void Release_Twice_FailsBecauseHoldAccountCannotGoNegative()
    {
        PostHold(3_000);
        PostRelease(3_000);

        Assert.Throws<InsufficientFundsException>(() => PostRelease(3_000));
    }

    [Fact]
    public void ReversingTheHold_AfterRelease_FailsBecauseHoldIsEmpty()
    {
        var holdTransaction = PostHold(3_000);
        PostRelease(3_000);

        Assert.Throws<InsufficientFundsException>(
            () => Apply(holdTransaction.CreateReversal(Now.AddMinutes(5))));
    }

    private static Money Usd(long minorUnits) => Money.Of(minorUnits, Currency.Usd);

    private LedgerTransaction PostHold(long minorUnits)
    {
        var amount = Usd(minorUnits);
        var transaction = LedgerTransaction.Post(
            LedgerTransactionType.Hold,
            [new EntryDraft(source.Id, amount.Negate()), new EntryDraft(hold.Id, amount)],
            Now);

        Apply(transaction);
        return transaction;
    }

    private LedgerTransaction PostRelease(long minorUnits)
    {
        var amount = Usd(minorUnits);
        var transaction = LedgerTransaction.Post(
            LedgerTransactionType.Release,
            [new EntryDraft(hold.Id, amount.Negate()), new EntryDraft(destination.Id, amount)],
            Now);

        Apply(transaction);
        return transaction;
    }

    private void Apply(LedgerTransaction transaction)
    {
        var accounts = new[] { source, destination, hold }.ToDictionary(account => account.Id);

        foreach (var entry in transaction.Entries)
        {
            accounts[entry.AccountId].Apply(entry.Amount);
        }
    }
}