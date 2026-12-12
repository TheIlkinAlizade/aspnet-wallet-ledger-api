namespace WalletLedger.Domain;

public enum LedgerTransactionType
{
    Deposit,
    Withdrawal,
    Transfer,
    Reversal,
    Hold,
    Release
}