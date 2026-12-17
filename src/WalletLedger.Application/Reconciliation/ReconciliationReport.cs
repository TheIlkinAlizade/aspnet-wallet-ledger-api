namespace WalletLedger.Application.Reconciliation;

public sealed record ReconciliationReport(
    DateTimeOffset StartedAt,
    DateTimeOffset FinishedAt,
    int AccountsChecked,
    long EntriesChecked,
    IReadOnlyList<ReconciliationDiscrepancy> Discrepancies)
{
    public bool IsClean => Discrepancies.Count == 0;

    public string Describe() =>
        IsClean
            ? "clean"
            : string.Join(
                "; ",
                Discrepancies.Select(discrepancy =>
                    $"{discrepancy.Check} {discrepancy.Subject} expected {discrepancy.Expected} actual {discrepancy.Actual}"));
}