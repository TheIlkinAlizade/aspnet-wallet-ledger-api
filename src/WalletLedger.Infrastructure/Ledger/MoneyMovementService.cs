using WalletLedger.Application.Accounts;
using WalletLedger.Application.Ledger;
using WalletLedger.Domain;
using WalletLedger.Infrastructure.Accounts;
using WalletLedger.Infrastructure.Persistence;

namespace WalletLedger.Infrastructure.Ledger;

internal sealed class MoneyMovementService(WalletDbContext dbContext, TimeProvider timeProvider)
    : IMoneyMovementService
{
    public Task<MovementResult> DepositAsync(
        Guid userId, Guid accountId, string amount, CancellationToken cancellationToken) =>
        PostAsync(LedgerTransactionType.Deposit, userId, accountId, amount, isCredit: true, cancellationToken);

    public Task<MovementResult> WithdrawAsync(
        Guid userId, Guid accountId, string amount, CancellationToken cancellationToken) =>
        PostAsync(LedgerTransactionType.Withdrawal, userId, accountId, amount, isCredit: false, cancellationToken);

    private async Task<MovementResult> PostAsync(
        LedgerTransactionType type,
        Guid userId,
        Guid accountId,
        string amountText,
        bool isCredit,
        CancellationToken cancellationToken)
    {
        var currency = await dbContext.GetOwnedCurrencyAsync(userId, accountId, cancellationToken);
        var amount = AmountParser.ParsePositive(amountText, currency);
        var accountDelta = isCredit ? amount : amount.Negate();
        var clearingId = await dbContext.GetClearingAccountIdAsync(currency, cancellationToken);

        await using var transaction = await AmbientTransaction.BeginOrJoinAsync(dbContext, cancellationToken);

        var locked = await dbContext.LockAsync([accountId, clearingId], cancellationToken);
        var account = locked[accountId];
        var clearing = locked[clearingId];

        account.Apply(accountDelta);
        clearing.Apply(accountDelta.Negate());

        var ledgerTransaction = LedgerTransaction.Post(
            type,
            [new EntryDraft(account.Id, accountDelta), new EntryDraft(clearing.Id, accountDelta.Negate())],
            timeProvider.GetUtcNow());

        dbContext.LedgerTransactions.Add(ledgerTransaction);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new MovementResult(ledgerTransaction.Id, AccountView.From(account));
    }
}