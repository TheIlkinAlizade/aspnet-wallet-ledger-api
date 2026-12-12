namespace WalletLedger.Application.Idempotency;

public interface IIdempotencyService
{
    Task<IIdempotencyScope> BeginAsync(
        Guid userId, string key, string requestHash, CancellationToken cancellationToken);
}