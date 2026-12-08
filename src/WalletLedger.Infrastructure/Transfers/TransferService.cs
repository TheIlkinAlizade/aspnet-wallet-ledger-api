using WalletLedger.Application.Events;
using WalletLedger.Application.Transfers;
using WalletLedger.Domain;
using WalletLedger.Infrastructure.Accounts;
using WalletLedger.Infrastructure.Ledger;
using WalletLedger.Infrastructure.Outbox;
using WalletLedger.Infrastructure.Persistence;

namespace WalletLedger.Infrastructure.Transfers;

internal sealed class TransferService(WalletDbContext dbContext, TimeProvider timeProvider) : ITransferService
{
    public async Task<TransferView> TransferAsync(
        Guid userId,
        Guid sourceAccountId,
        Guid destinationAccountId,
        string amountText,
        CancellationToken cancellationToken)
    {
        var currency = await dbContext.GetOwnedCurrencyAsync(userId, sourceAccountId, cancellationToken);
        await dbContext.EnsureTransferTargetAsync(destinationAccountId, cancellationToken);
        var amount = AmountParser.ParsePositive(amountText, currency);

        await using var transaction = await AmbientTransaction.BeginOrJoinAsync(dbContext, cancellationToken);

        var locked = await dbContext.LockAsync([sourceAccountId, destinationAccountId], cancellationToken);
        var source = locked[sourceAccountId];
        var destination = locked[destinationAccountId];
        var now = timeProvider.GetUtcNow();

        var ledgerTransaction = LedgerTransaction.Post(
            LedgerTransactionType.Transfer,
            [new EntryDraft(source.Id, amount.Negate()), new EntryDraft(destination.Id, amount)],
            now);

        var transfer = Transfer.Create(source, destination, amount, ledgerTransaction.Id, now);

        source.Apply(amount.Negate());
        destination.Apply(amount);

        dbContext.LedgerTransactions.Add(ledgerTransaction);
        dbContext.Transfers.Add(transfer);
        dbContext.AddOutboxMessage(TransferCompleted.TypeName, TransferCompleted.From(transfer), now);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return TransferView.From(transfer);
    }
}