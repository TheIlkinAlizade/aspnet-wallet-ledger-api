using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using WalletLedger.Application.Events;
using WalletLedger.Application.Exceptions;
using WalletLedger.Application.Transfers;
using WalletLedger.Domain;
using WalletLedger.Infrastructure.Accounts;
using WalletLedger.Infrastructure.Ledger;
using WalletLedger.Infrastructure.Outbox;
using WalletLedger.Infrastructure.Persistence;
using WalletLedger.Infrastructure.Velocity;

namespace WalletLedger.Infrastructure.Transfers;

internal sealed class TransferService(
    WalletDbContext dbContext,
    TimeProvider timeProvider,
    IOptions<VelocityOptions> velocityOptions) : ITransferService
{
    private sealed record Staging(Account Source, Account Destination, Money Amount, DateTimeOffset Now);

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
        var policy = velocityOptions.Value.PolicyFor(currency);
        var holdAccountId = await dbContext.GetHoldAccountIdAsync(currency, cancellationToken);
        var expectFlag = (await EvaluateAsync(policy, sourceAccountId, amount, cancellationToken)).IsFlagged;

        await using var transaction = await AmbientTransaction.BeginOrJoinAsync(dbContext, cancellationToken);

        var locked = await dbContext.LockAsync(
            LockSet(sourceAccountId, destinationAccountId, holdAccountId, expectFlag), cancellationToken);
        var verdict = await EvaluateAsync(policy, sourceAccountId, amount, cancellationToken);
        var staging = new Staging(
            locked[sourceAccountId], locked[destinationAccountId], amount, timeProvider.GetUtcNow());

        var transfer = verdict.IsFlagged
            ? StageHold(staging, RequireHold(locked, holdAccountId), verdict)
            : StageDirect(staging);

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return TransferView.From(transfer);
    }

    private async Task<VelocityVerdict> EvaluateAsync(
        VelocityPolicy policy, Guid sourceAccountId, Money amount, CancellationToken cancellationToken)
    {
        var since = timeProvider.GetUtcNow() - policy.Window;
        var recent = dbContext.Transfers
            .AsNoTracking()
            .Where(transfer => transfer.SourceAccountId == sourceAccountId && transfer.CreatedAt > since);

        var count = await recent.CountAsync(cancellationToken);
        var total = await recent.SumAsync(transfer => transfer.AmountMinorUnits, cancellationToken);

        return VelocityRule.Evaluate(policy, new VelocityActivity(count, total), amount);
    }

    private Transfer StageDirect(Staging staging)
    {
        var (source, destination, amount, now) = staging;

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
        return transfer;
    }

    private Transfer StageHold(Staging staging, Account hold, VelocityVerdict verdict)
    {
        var (source, destination, amount, now) = staging;

        var holdTransaction = LedgerTransaction.Post(
            LedgerTransactionType.Hold,
            [new EntryDraft(source.Id, amount.Negate()), new EntryDraft(hold.Id, amount)],
            now);

        var transfer = Transfer.CreateFlagged(
            source, destination, amount, holdTransaction.Id, verdict.Describe(), now);

        source.Apply(amount.Negate());
        hold.Apply(amount);

        dbContext.LedgerTransactions.Add(holdTransaction);
        dbContext.Transfers.Add(transfer);
        dbContext.AddOutboxMessage(TransferFlagged.TypeName, TransferFlagged.From(transfer), now);
        return transfer;
    }

    private static Guid[] LockSet(Guid sourceId, Guid destinationId, Guid holdId, bool includeHold) =>
        includeHold ? [sourceId, destinationId, holdId] : [sourceId, destinationId];

    private static Account RequireHold(IReadOnlyDictionary<Guid, Account> locked, Guid holdId) =>
        locked.TryGetValue(holdId, out var hold)
            ? hold
            : throw new ConflictException("Account activity changed while the transfer was processed. Retry the request.");
}