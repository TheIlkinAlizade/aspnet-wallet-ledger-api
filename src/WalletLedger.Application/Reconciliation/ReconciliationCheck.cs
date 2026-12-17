namespace WalletLedger.Application.Reconciliation;

public enum ReconciliationCheck
{
    CurrencyImbalance,
    TransactionImbalance,
    BalanceDrift,
    EntryCurrencyMismatch,
    HoldMismatch
}