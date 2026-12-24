namespace WalletLedger.Application.Statements;

public interface IStatementGenerator
{
    Task<int> GenerateDueAsync(CancellationToken cancellationToken);

    Task<StatementDayResult> GenerateDayAsync(DateOnly day, CancellationToken cancellationToken);
}