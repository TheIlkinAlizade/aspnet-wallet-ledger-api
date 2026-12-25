namespace WalletLedger.Application.Statements;

public interface IStatementService
{
    Task<StatementView> GetAsync(Guid userId, Guid accountId, DateOnly day, CancellationToken cancellationToken);

    Task<StatementPage> ListAsync(Guid userId, StatementQuery query, CancellationToken cancellationToken);
}