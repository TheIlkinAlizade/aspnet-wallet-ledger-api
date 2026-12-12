namespace WalletLedger.Domain;

public sealed record VelocityPolicy
{
    public VelocityPolicy(Currency currency, int maxTransfers, TimeSpan window, long maxTotalMinorUnits)
    {
        ArgumentNullException.ThrowIfNull(currency);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxTransfers, 1);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(window, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxTotalMinorUnits, 1L);

        Currency = currency;
        MaxTransfers = maxTransfers;
        Window = window;
        MaxTotalMinorUnits = maxTotalMinorUnits;
    }

    public Currency Currency { get; }
    public int MaxTransfers { get; }
    public TimeSpan Window { get; }
    public long MaxTotalMinorUnits { get; }
}