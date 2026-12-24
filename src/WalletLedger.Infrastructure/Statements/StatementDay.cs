namespace WalletLedger.Infrastructure.Statements;

public sealed class StatementDay
{
    public DateOnly Day { get; init; }
    public DateTimeOffset GeneratedAt { get; init; }
    public int StatementCount { get; set; }
}