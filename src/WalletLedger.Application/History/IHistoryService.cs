namespace WalletLedger.Application.History;

public interface IHistoryService
{
    Task<HistoryPage> GetAsync(Guid userId, HistoryQuery query, CancellationToken cancellationToken);
}