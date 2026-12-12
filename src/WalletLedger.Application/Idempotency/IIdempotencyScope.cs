namespace WalletLedger.Application.Idempotency;

public interface IIdempotencyScope : IAsyncDisposable
{
    StoredResponse? Replay { get; }

    Task CompleteAsync(int statusCode, string body, CancellationToken cancellationToken);
}