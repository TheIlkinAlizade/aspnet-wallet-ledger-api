using System.Data;
using Microsoft.EntityFrameworkCore;
using WalletLedger.Application.Exceptions;
using WalletLedger.Application.Idempotency;
using WalletLedger.Infrastructure.Persistence;

namespace WalletLedger.Infrastructure.Idempotency;

internal sealed class IdempotencyService(WalletDbContext dbContext, TimeProvider timeProvider)
    : IIdempotencyService
{
    private static readonly TimeSpan Retention = TimeSpan.FromHours(24);

    public async Task<IIdempotencyScope> BeginAsync(
        Guid userId, string key, string requestHash, CancellationToken cancellationToken)
    {
        var transaction = await dbContext.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted, cancellationToken);

        try
        {
            var replay = await ClaimOrLoadReplayAsync(userId, key, requestHash, cancellationToken);
            return new IdempotencyScope(dbContext, transaction, userId, key, replay);
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    private async Task<StoredResponse?> ClaimOrLoadReplayAsync(
        Guid userId, string key, string requestHash, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        if (await TryClaimAsync(userId, key, requestHash, now, cancellationToken))
        {
            return null;
        }

        var existing = await dbContext.IdempotencyKeys
            .AsNoTracking()
            .SingleAsync(record => record.UserId == userId && record.Key == key, cancellationToken);

        EnsureSameRequest(existing, requestHash);
        return new StoredResponse(existing.ResponseStatusCode, existing.ResponseBody);
    }

    private async Task<bool> TryClaimAsync(
        Guid userId, string key, string requestHash, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var expiresAt = now.Add(Retention);

        var affected = await dbContext.Database.ExecuteSqlAsync(
            $"""
             INSERT INTO "IdempotencyKeys"
                 ("UserId", "Key", "RequestHash", "ResponseStatusCode", "ResponseBody", "CreatedAt", "ExpiresAt")
             VALUES ({userId}, {key}, {requestHash}, 0, '', {now}, {expiresAt})
             ON CONFLICT ("UserId", "Key") DO UPDATE
             SET "RequestHash" = EXCLUDED."RequestHash",
                 "ResponseStatusCode" = 0,
                 "ResponseBody" = '',
                 "CreatedAt" = EXCLUDED."CreatedAt",
                 "ExpiresAt" = EXCLUDED."ExpiresAt"
             WHERE "IdempotencyKeys"."ExpiresAt" <= EXCLUDED."CreatedAt"
             """,
            cancellationToken);

        return affected == 1;
    }

    private static void EnsureSameRequest(IdempotencyRecord existing, string requestHash)
    {
        if (!string.Equals(existing.RequestHash, requestHash, StringComparison.Ordinal))
        {
            throw new IdempotencyKeyMismatchException();
        }
    }
}