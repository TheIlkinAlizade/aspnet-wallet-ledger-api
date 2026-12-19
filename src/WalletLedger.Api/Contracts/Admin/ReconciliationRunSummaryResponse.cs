using WalletLedger.Application.Reconciliation;

namespace WalletLedger.Api.Contracts.Admin;

public sealed record ReconciliationRunSummaryResponse(
    Guid Id,
    DateTimeOffset StartedAt,
    DateTimeOffset FinishedAt,
    int AccountsChecked,
    long EntriesChecked,
    bool IsClean,
    int DiscrepancyCount,
    Guid? TriggeredByUserId)
{
    public static ReconciliationRunSummaryResponse From(ReconciliationRunSummary summary) => new(
        summary.Id,
        summary.StartedAt,
        summary.FinishedAt,
        summary.AccountsChecked,
        summary.EntriesChecked,
        summary.IsClean,
        summary.DiscrepancyCount,
        summary.TriggeredByUserId);
}