using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WalletLedger.Application.Outbox;
using WalletLedger.Infrastructure.Outbox;
using WalletLedger.Infrastructure.Persistence;

namespace WalletLedger.Api.IntegrationTests.Infrastructure;

public static class OutboxTestData
{
    public static async Task ResetAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WalletDbContext>();
        await dbContext.OutboxMessages.ExecuteDeleteAsync();

        services.GetRequiredService<HandlerProbe>().Clear();
        services.GetRequiredService<HandlerGate>().Reset();
    }

    public static async Task<Guid> SeedAsync(IServiceProvider services, string type, string payload = "{}")
    {
        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WalletDbContext>();
        var occurredAt = DateTimeOffset.UtcNow.AddSeconds(-1);

        var message = new OutboxMessage
        {
            Id = Guid.CreateVersion7(),
            Type = type,
            Payload = payload,
            OccurredAt = occurredAt,
            NextAttemptAt = occurredAt
        };

        dbContext.OutboxMessages.Add(message);
        await dbContext.SaveChangesAsync();
        return message.Id;
    }

    public static async Task<OutboxMessage> GetAsync(IServiceProvider services, Guid id)
    {
        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WalletDbContext>();
        return await dbContext.OutboxMessages.AsNoTracking().SingleAsync(message => message.Id == id);
    }

    public static async Task MakeDueAsync(IServiceProvider services, Guid id)
    {
        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WalletDbContext>();
        var due = DateTimeOffset.UtcNow.AddMinutes(-1);

        await dbContext.OutboxMessages
            .Where(message => message.Id == id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(message => message.NextAttemptAt, due));
    }

    public static async Task<int> CountProcessedAsync(IServiceProvider services, string type)
    {
        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WalletDbContext>();
        return await dbContext.OutboxMessages.CountAsync(
            message => message.Type == type && message.ProcessedAt != null);
    }

    public static async Task<int> ProcessBatchAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var processor = scope.ServiceProvider.GetRequiredService<IOutboxProcessor>();
        return await processor.ProcessBatchAsync(CancellationToken.None);
    }
}