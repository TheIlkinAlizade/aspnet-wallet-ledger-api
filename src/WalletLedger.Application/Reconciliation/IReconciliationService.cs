namespace WalletLedger.Application.Reconciliation;

public interface IReconciliationService
{
    Task<ReconciliationReport> RunAsync(CancellationToken cancellationToken);
}