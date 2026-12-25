namespace WalletLedger.Application.Statements;

public sealed record StatementQuery(Guid AccountId, DateOnly? From, DateOnly? To, DateOnly? After, int Limit);