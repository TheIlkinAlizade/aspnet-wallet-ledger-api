namespace WalletLedger.Application.Reconciliation;

public sealed record ReconciliationRunSummary(
    Guid Id,
    DateTimeOffset StartedAt,
    DateTimeOffset FinishedAt,
    int AccountsChecked,
    long EntriesChecked,
    int DiscrepancyCount,
    Guid? TriggeredByUserId)
{
    public bool IsClean => DiscrepancyCount == 0;
}