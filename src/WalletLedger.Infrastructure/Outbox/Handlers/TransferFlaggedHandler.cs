using System.Text.Json;
using Microsoft.Extensions.Logging;
using WalletLedger.Application.Events;
using WalletLedger.Application.Outbox;

namespace WalletLedger.Infrastructure.Outbox.Handlers;

internal sealed class TransferFlaggedHandler(ILogger<TransferFlaggedHandler> logger) : IOutboxHandler
{
    public string Type => TransferFlagged.TypeName;

    public Task HandleAsync(string payload, CancellationToken cancellationToken)
    {
        var flagged = JsonSerializer.Deserialize<TransferFlagged>(payload, OutboxJson.Options)
            ?? throw new InvalidOperationException("The TransferFlagged payload is empty.");

        logger.LogWarning("Transfer {TransferId} flagged for review: {Reason}", flagged.TransferId, flagged.Reason);
        return Task.CompletedTask;
    }
}