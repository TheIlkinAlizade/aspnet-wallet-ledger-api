namespace WalletLedger.Infrastructure.Reconciliation;

public sealed class ReconciliationRun
{
    public Guid Id { get; init; }
    public DateTimeOffset StartedAt { get; init; }
    public DateTimeOffset FinishedAt { get; init; }
    public int AccountsChecked { get; init; }
    public long EntriesChecked { get; init; }
    public int DiscrepancyCount { get; init; }
    public string Details { get; init; } = "[]";
    public Guid? TriggeredByUserId { get; init; }
}