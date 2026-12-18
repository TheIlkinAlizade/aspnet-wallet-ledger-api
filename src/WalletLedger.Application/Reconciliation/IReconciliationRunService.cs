namespace WalletLedger.Application.Reconciliation;

public interface IReconciliationRunService
{
    Task<ReconciliationRunView?> RunAndRecordAsync(Guid? triggeredByUserId, CancellationToken cancellationToken);

    Task<ReconciliationRunView> GetLatestAsync(CancellationToken cancellationToken);

    Task<ReconciliationRunView> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<ReconciliationRunSummary>> ListRecentAsync(int limit, CancellationToken cancellationToken);
}