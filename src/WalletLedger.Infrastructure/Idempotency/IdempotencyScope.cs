using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using WalletLedger.Application.Idempotency;
using WalletLedger.Infrastructure.Persistence;

namespace WalletLedger.Infrastructure.Idempotency;

internal sealed class IdempotencyScope(
    WalletDbContext dbContext,
    IDbContextTransaction transaction,
    Guid userId,
    string key,
    StoredResponse? replay) : IIdempotencyScope
{
    public StoredResponse? Replay { get; } = replay;

    public async Task CompleteAsync(int statusCode, string body, CancellationToken cancellationToken)
    {
        EnsureOwnsKey();

        var updated = await dbContext.IdempotencyKeys
            .Where(record => record.UserId == userId && record.Key == key)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(record => record.ResponseStatusCode, statusCode)
                    .SetProperty(record => record.ResponseBody, body),
                cancellationToken);

        if (updated != 1)
        {
            throw new InvalidOperationException("The claimed idempotency key row is missing.");
        }

        await transaction.CommitAsync(cancellationToken);
    }

    public ValueTask DisposeAsync() => transaction.DisposeAsync();

    private void EnsureOwnsKey()
    {
        if (Replay is not null)
        {
            throw new InvalidOperationException("A replayed request must not be completed.");
        }
    }
}