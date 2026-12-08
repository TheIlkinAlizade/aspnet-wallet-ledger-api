using System.Text.Json;
using WalletLedger.Infrastructure.Persistence;

namespace WalletLedger.Infrastructure.Outbox;

internal static class OutboxWriter
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public static void AddOutboxMessage<TEvent>(
        this WalletDbContext dbContext, string type, TEvent payload, DateTimeOffset occurredAt)
    {
        dbContext.OutboxMessages.Add(new OutboxMessage
        {
            Id = Guid.CreateVersion7(),
            Type = type,
            Payload = JsonSerializer.Serialize(payload, SerializerOptions),
            OccurredAt = occurredAt,
            NextAttemptAt = occurredAt
        });
    }
}