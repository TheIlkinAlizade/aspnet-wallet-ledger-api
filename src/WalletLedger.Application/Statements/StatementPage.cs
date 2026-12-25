namespace WalletLedger.Application.Statements;

public sealed record StatementPage(IReadOnlyList<StatementView> Items, DateOnly? NextCursor);