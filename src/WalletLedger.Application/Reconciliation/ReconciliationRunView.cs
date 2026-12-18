namespace WalletLedger.Application.Reconciliation;

public sealed record ReconciliationRunView(
    Guid Id,
    DateTimeOffset StartedAt,
    DateTimeOffset FinishedAt,
    int AccountsChecked,
    long EntriesChecked,
    IReadOnlyList<ReconciliationDiscrepancy> Discrepancies,
    Guid? TriggeredByUserId)
{
    public bool IsClean => Discrepancies.Count == 0;
}