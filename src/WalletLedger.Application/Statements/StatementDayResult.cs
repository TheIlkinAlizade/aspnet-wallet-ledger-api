namespace WalletLedger.Application.Statements;

public sealed record StatementDayResult(DateOnly Day, bool Generated, int StatementCount);