namespace WalletLedger.Infrastructure.Reconciliation;

internal sealed class DiscrepancyRow
{
    public string Subject { get; init; } = string.Empty;
    public long Expected { get; init; }
    public long Actual { get; init; }
}