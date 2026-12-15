using System.Text.Json;
using Microsoft.Extensions.Logging;
using WalletLedger.Application.Events;
using WalletLedger.Application.Outbox;

namespace WalletLedger.Infrastructure.Outbox.Handlers;

internal sealed class TransferRejectedHandler(ILogger<TransferRejectedHandler> logger) : IOutboxHandler
{
    public string Type => TransferRejected.TypeName;

    public Task HandleAsync(string payload, CancellationToken cancellationToken)
    {
        var rejected = JsonSerializer.Deserialize<TransferRejected>(payload, OutboxJson.Options)
            ?? throw new InvalidOperationException("The TransferRejected payload is empty.");

        logger.LogInformation("Transfer {TransferId} rejected after review", rejected.TransferId);
        return Task.CompletedTask;
    }
}