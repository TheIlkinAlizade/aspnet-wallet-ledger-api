using System.Text.Json;

namespace WalletLedger.Infrastructure.Outbox;

internal static class OutboxJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
}