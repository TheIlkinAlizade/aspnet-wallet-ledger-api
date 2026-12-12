using System.Text.Json;
using Microsoft.Extensions.Logging;
using WalletLedger.Application.Events;
using WalletLedger.Application.Outbox;

namespace WalletLedger.Infrastructure.Outbox.Handlers;

internal sealed class TransferCompletedHandler(ILogger<TransferCompletedHandler> logger) : IOutboxHandler
{
    public string Type => TransferCompleted.TypeName;

    public Task HandleAsync(string payload, CancellationToken cancellationToken)
    {
        var completed = JsonSerializer.Deserialize<TransferCompleted>(payload, OutboxJson.Options)
            ?? throw new InvalidOperationException("The TransferCompleted payload is empty.");

        logger.LogInformation("Transfer {TransferId} completed", completed.TransferId);
        return Task.CompletedTask;
    }
}