using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WalletLedger.Application.Outbox;
using WalletLedger.Infrastructure.Persistence;

namespace WalletLedger.Infrastructure.Outbox;

internal sealed class OutboxProcessor(
    WalletDbContext dbContext,
    IServiceScopeFactory scopeFactory,
    IOptions<OutboxOptions> options,
    TimeProvider timeProvider,
    ILogger<OutboxProcessor> logger) : IOutboxProcessor
{
    private const int MaxErrorLength = 500;

    private readonly OutboxOptions settings = options.Value;

    public async Task<int> ProcessBatchAsync(CancellationToken cancellationToken)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        var messages = await ClaimDueMessagesAsync(cancellationToken);

        foreach (var message in messages)
        {
            await DeliverAsync(message, cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return messages.Count;
    }

    private Task<List<OutboxMessage>> ClaimDueMessagesAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        return dbContext.OutboxMessages
            .FromSql($"""
                      SELECT * FROM "OutboxMessages"
                      WHERE "ProcessedAt" IS NULL
                        AND "DeadLetteredAt" IS NULL
                        AND "NextAttemptAt" <= {now}
                      ORDER BY "OccurredAt"
                      LIMIT {settings.BatchSize}
                      FOR UPDATE SKIP LOCKED
                      """)
            .ToListAsync(cancellationToken);
    }

    private async Task DeliverAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        try
        {
            await InvokeHandlerAsync(message, cancellationToken);
            message.ProcessedAt = timeProvider.GetUtcNow();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            RecordFailure(message, exception);
        }
    }

    private async Task InvokeHandlerAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();

        var handler = scope.ServiceProvider.GetServices<IOutboxHandler>()
                          .FirstOrDefault(candidate => candidate.Type == message.Type)
                      ?? throw new InvalidOperationException($"No handler is registered for '{message.Type}'.");

        await handler.HandleAsync(message.Payload, cancellationToken);
    }

    private void RecordFailure(OutboxMessage message, Exception exception)
    {
        var now = timeProvider.GetUtcNow();

        message.Attempts++;
        message.LastError = Truncate($"{exception.GetType().Name}: {exception.Message}");

        if (message.Attempts >= settings.MaxAttempts)
        {
            message.DeadLetteredAt = now;
            logger.LogError(
                exception, "Outbox message {MessageId} of type {Type} dead-lettered after {Attempts} attempts",
                message.Id, message.Type, message.Attempts);
            return;
        }

        message.NextAttemptAt = now + BackoffFor(message.Attempts);
        logger.LogWarning(
            exception, "Outbox message {MessageId} of type {Type} failed on attempt {Attempts}",
            message.Id, message.Type, message.Attempts);
    }

    private TimeSpan BackoffFor(int attempts)
    {
        var seconds = settings.BaseDelaySeconds * Math.Pow(2, attempts - 1);
        return TimeSpan.FromSeconds(Math.Min(seconds, settings.MaxDelaySeconds));
    }

    private static string Truncate(string text) =>
        text.Length <= MaxErrorLength ? text : text[..MaxErrorLength];
}