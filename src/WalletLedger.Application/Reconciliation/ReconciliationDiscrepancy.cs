namespace WalletLedger.Application.Reconciliation;

public sealed record ReconciliationDiscrepancy(
    ReconciliationCheck Check,
    string Subject,
    long Expected,
    long Actual);