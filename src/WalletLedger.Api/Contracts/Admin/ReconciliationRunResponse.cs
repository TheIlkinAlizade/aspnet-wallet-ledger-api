using WalletLedger.Application.Reconciliation;

namespace WalletLedger.Api.Contracts.Admin;

public sealed record ReconciliationRunResponse(
    Guid Id,
    DateTimeOffset StartedAt,
    DateTimeOffset FinishedAt,
    int AccountsChecked,
    long EntriesChecked,
    bool IsClean,
    int DiscrepancyCount,
    IReadOnlyList<DiscrepancyResponse> Discrepancies,
    Guid? TriggeredByUserId)
{
    public static ReconciliationRunResponse From(ReconciliationRunView view) => new(
        view.Id,
        view.StartedAt,
        view.FinishedAt,
        view.AccountsChecked,
        view.EntriesChecked,
        view.IsClean,
        view.Discrepancies.Count,
        view.Discrepancies
            .Select(discrepancy => new DiscrepancyResponse(
                discrepancy.Check.ToString(), discrepancy.Subject, discrepancy.Expected, discrepancy.Actual))
            .ToList(),
        view.TriggeredByUserId);
}