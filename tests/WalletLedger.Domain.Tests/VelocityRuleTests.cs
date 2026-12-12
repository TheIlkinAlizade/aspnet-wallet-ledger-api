namespace WalletLedger.Domain.Tests;

public class VelocityRuleTests
{
    private static readonly VelocityPolicy Policy = new(Currency.Usd, 3, TimeSpan.FromMinutes(10), 100_000);

    private static Money Usd(long minorUnits) => Money.Of(minorUnits, Currency.Usd);

    [Fact]
    public void Evaluate_WithinBothLimits_IsNotFlagged()
    {
        var verdict = VelocityRule.Evaluate(Policy, new VelocityActivity(2, 50_000), Usd(10_000));

        Assert.False(verdict.IsFlagged);
    }

    [Fact]
    public void Evaluate_NoRecentActivity_IsNotFlagged()
    {
        var verdict = VelocityRule.Evaluate(Policy, VelocityActivity.None, Usd(100_000));

        Assert.False(verdict.IsFlagged);
    }

    [Fact]
    public void Evaluate_LastAllowedTransfer_IsNotFlagged()
    {
        var verdict = VelocityRule.Evaluate(Policy, new VelocityActivity(2, 0), Usd(1));

        Assert.False(verdict.IsFlagged);
    }

    [Fact]
    public void Evaluate_TransferBeyondCountLimit_IsFlagged()
    {
        var verdict = VelocityRule.Evaluate(Policy, new VelocityActivity(3, 0), Usd(1));

        Assert.Equal([VelocityReason.TooManyTransfers], verdict.Reasons);
    }

    [Fact]
    public void Evaluate_TotalExactlyAtLimit_IsNotFlagged()
    {
        var verdict = VelocityRule.Evaluate(Policy, new VelocityActivity(0, 90_000), Usd(10_000));

        Assert.False(verdict.IsFlagged);
    }

    [Fact]
    public void Evaluate_TotalOneOverLimit_IsFlagged()
    {
        var verdict = VelocityRule.Evaluate(Policy, new VelocityActivity(0, 90_000), Usd(10_001));

        Assert.Equal([VelocityReason.TotalAmountExceeded], verdict.Reasons);
    }

    [Fact]
    public void Evaluate_BothLimitsExceeded_ReportsBothReasons()
    {
        var verdict = VelocityRule.Evaluate(Policy, new VelocityActivity(3, 100_000), Usd(1));

        Assert.Equal(
            [VelocityReason.TooManyTransfers, VelocityReason.TotalAmountExceeded],
            verdict.Reasons);
    }

    [Fact]
    public void Evaluate_WindowAlreadyAboveTotalLimit_FlagsAnyAmount()
    {
        var verdict = VelocityRule.Evaluate(Policy, new VelocityActivity(0, 200_000), Usd(1));

        Assert.True(verdict.IsFlagged);
    }

    [Fact]
    public void Evaluate_RecentTotalNearLongMaximum_DoesNotOverflow()
    {
        var verdict = VelocityRule.Evaluate(Policy, new VelocityActivity(0, long.MaxValue), Usd(1));

        Assert.Equal([VelocityReason.TotalAmountExceeded], verdict.Reasons);
    }

    [Fact]
    public void Evaluate_AmountInOtherCurrency_Throws()
    {
        Assert.Throws<CurrencyMismatchException>(
            () => VelocityRule.Evaluate(Policy, VelocityActivity.None, Money.Of(1, Currency.Eur)));
    }

    [Fact]
    public void Describe_JoinsReasonNames()
    {
        var verdict = VelocityRule.Evaluate(Policy, new VelocityActivity(3, 100_000), Usd(1));

        Assert.Equal("TooManyTransfers,TotalAmountExceeded", verdict.Describe());
    }

    [Theory]
    [InlineData(0, 10, 100)]
    [InlineData(1, 0, 100)]
    [InlineData(1, -5, 100)]
    [InlineData(1, 10, 0)]
    public void Policy_WithInvalidValues_Throws(int maxTransfers, int windowMinutes, long maxTotal)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new VelocityPolicy(Currency.Usd, maxTransfers, TimeSpan.FromMinutes(windowMinutes), maxTotal));
    }
}