using System.Text.Json;
using System.Text.Json.Serialization;

namespace WalletLedger.Infrastructure.Reconciliation;

internal static class ReconciliationJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
}