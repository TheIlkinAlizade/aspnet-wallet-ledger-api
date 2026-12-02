using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace WalletLedger.Infrastructure.Persistence;

internal sealed class AmbientTransaction : IAsyncDisposable
{
    private readonly IDbContextTransaction? owned;

    private AmbientTransaction(IDbContextTransaction? owned)
    {
        this.owned = owned;
    }

    public static async Task<AmbientTransaction> BeginOrJoinAsync(
        WalletDbContext dbContext, CancellationToken cancellationToken)
    {
        if (dbContext.Database.CurrentTransaction is not null)
        {
            return new AmbientTransaction(null);
        }

        return new AmbientTransaction(await dbContext.Database.BeginTransactionAsync(cancellationToken));
    }

    public Task CommitAsync(CancellationToken cancellationToken) =>
        owned?.CommitAsync(cancellationToken) ?? Task.CompletedTask;

    public ValueTask DisposeAsync() => owned?.DisposeAsync() ?? ValueTask.CompletedTask;
}