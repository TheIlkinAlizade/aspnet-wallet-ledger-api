using Microsoft.EntityFrameworkCore;
using WalletLedger.Application.Events;
using WalletLedger.Application.Exceptions;
using WalletLedger.Application.Review;
using WalletLedger.Domain;
using WalletLedger.Infrastructure.Accounts;
using WalletLedger.Infrastructure.Outbox;
using WalletLedger.Infrastructure.Persistence;

namespace WalletLedger.Infrastructure.Review;

internal sealed class TransferReviewService(WalletDbContext dbContext, TimeProvider timeProvider)
    : ITransferReviewService
{
    private enum Decision
    {
        Approve,
        Reject
    }

    public async Task<ReviewTransferPage> ListPendingAsync(
        Guid? after, int limit, CancellationToken cancellationToken)
    {
        var rows = await dbContext.Transfers
            .FromSql($"""
                      SELECT * FROM "Transfers"
                      WHERE "Status" = 'PendingReview' AND "Id" > {after ?? Guid.Empty}
                      ORDER BY "Id"
                      LIMIT {limit + 1}
                      """)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var items = rows.Take(limit).Select(ReviewTransferView.From).ToList();
        var nextCursor = rows.Count > limit ? items[^1].Id : (Guid?)null;

        return new ReviewTransferPage(items, nextCursor);
    }

    public Task<ReviewTransferView> ApproveAsync(
        Guid reviewerUserId, Guid transferId, string? note, CancellationToken cancellationToken) =>
        DecideAsync(Decision.Approve, reviewerUserId, transferId, note, cancellationToken);

    public Task<ReviewTransferView> RejectAsync(
        Guid reviewerUserId, Guid transferId, string? note, CancellationToken cancellationToken) =>
        DecideAsync(Decision.Reject, reviewerUserId, transferId, note, cancellationToken);

    private async Task<ReviewTransferView> DecideAsync(
        Decision decision,
        Guid reviewerUserId,
        Guid transferId,
        string? note,
        CancellationToken cancellationToken)
    {
        await using var transaction = await AmbientTransaction.BeginOrJoinAsync(dbContext, cancellationToken);

        var transfer = await LockTransferAsync(transferId, cancellationToken);
        EnsurePendingReview(transfer);
        await EnsureReviewerIsNotInvolvedAsync(transfer, reviewerUserId, cancellationToken);

        var holdAccountId = await dbContext.GetHoldAccountIdAsync(transfer.Currency, cancellationToken);
        var counterpartId = decision == Decision.Approve ? transfer.DestinationAccountId : transfer.SourceAccountId;
        var locked = await dbContext.LockAsync([holdAccountId, counterpartId], cancellationToken);

        var now = timeProvider.GetUtcNow();
        var settlement = await BuildSettlementAsync(decision, transfer, holdAccountId, now, cancellationToken);

        Conclude(decision, transfer, reviewerUserId, note, settlement.Id, now);
        ApplyEntries(settlement, locked);

        dbContext.LedgerTransactions.Add(settlement);
        AddEvent(decision, transfer, now);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return ReviewTransferView.From(transfer);
    }

    private async Task<Transfer> LockTransferAsync(Guid transferId, CancellationToken cancellationToken)
    {
        var rows = await dbContext.Transfers
            .FromSql($"""SELECT * FROM "Transfers" WHERE "Id" = {transferId} FOR NO KEY UPDATE""")
            .ToListAsync(cancellationToken);

        return rows.SingleOrDefault() ?? throw new NotFoundException("Transfer not found.");
    }

    private static void EnsurePendingReview(Transfer transfer)
    {
        if (!transfer.IsPendingReview)
        {
            throw new ConflictException("This transfer is not pending review.");
        }
    }

    private async Task EnsureReviewerIsNotInvolvedAsync(
        Transfer transfer, Guid reviewerUserId, CancellationToken cancellationToken)
    {
        var involved = await dbContext.Accounts
            .AsNoTracking()
            .AnyAsync(
                account => (account.Id == transfer.SourceAccountId || account.Id == transfer.DestinationAccountId)
                           && account.OwnerUserId == reviewerUserId,
                cancellationToken);

        if (involved)
        {
            throw new ForbiddenException("A transfer involving your own accounts cannot be reviewed by you.");
        }
    }

    private async Task<LedgerTransaction> BuildSettlementAsync(
        Decision decision,
        Transfer transfer,
        Guid holdAccountId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (decision == Decision.Reject)
        {
            var hold = await dbContext.LedgerTransactions
                .Include(ledgerTransaction => ledgerTransaction.Entries)
                .SingleAsync(ledgerTransaction => ledgerTransaction.Id == transfer.LedgerTransactionId, cancellationToken);

            return hold.CreateReversal(now);
        }

        var amount = transfer.Amount;

        return LedgerTransaction.Post(
            LedgerTransactionType.Release,
            [new EntryDraft(holdAccountId, amount.Negate()), new EntryDraft(transfer.DestinationAccountId, amount)],
            now);
    }

    private static void Conclude(
        Decision decision,
        Transfer transfer,
        Guid reviewerUserId,
        string? note,
        Guid settlementLedgerTransactionId,
        DateTimeOffset now)
    {
        if (decision == Decision.Approve)
        {
            transfer.Approve(reviewerUserId, note, settlementLedgerTransactionId, now);
            return;
        }

        transfer.Reject(reviewerUserId, note, settlementLedgerTransactionId, now);
    }

    private static void ApplyEntries(LedgerTransaction settlement, IReadOnlyDictionary<Guid, Account> locked)
    {
        foreach (var entry in settlement.Entries)
        {
            locked[entry.AccountId].Apply(entry.Amount);
        }
    }

    private void AddEvent(Decision decision, Transfer transfer, DateTimeOffset now)
    {
        if (decision == Decision.Approve)
        {
            dbContext.AddOutboxMessage(TransferCompleted.TypeName, TransferCompleted.FromApproved(transfer), now);
            return;
        }

        dbContext.AddOutboxMessage(TransferRejected.TypeName, TransferRejected.From(transfer), now);
    }
}