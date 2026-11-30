using Microsoft.EntityFrameworkCore;
using WalletLedger.Application.Exceptions;
using WalletLedger.Domain;
using WalletLedger.Infrastructure.Persistence;

namespace WalletLedger.Infrastructure.Accounts;

internal static class AccountQueries
{
    public static async Task<Currency> GetOwnedCurrencyAsync(
        this WalletDbContext dbContext, Guid userId, Guid accountId, CancellationToken cancellationToken) =>
        await dbContext.Accounts
            .AsNoTracking()
            .Where(account => account.Id == accountId && account.OwnerUserId == userId)
            .Select(account => account.Currency)
            .FirstOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException("Account not found.");

    public static async Task EnsureTransferTargetAsync(
        this WalletDbContext dbContext, Guid accountId, CancellationToken cancellationToken)
    {
        var exists = await dbContext.Accounts
            .AsNoTracking()
            .AnyAsync(account => account.Id == accountId && account.Kind == AccountKind.User, cancellationToken);

        if (!exists)
        {
            throw new NotFoundException("Account not found.");
        }
    }

    public static async Task<Guid> GetClearingAccountIdAsync(
        this WalletDbContext dbContext, Currency currency, CancellationToken cancellationToken)
    {
        var id = await dbContext.Accounts
            .AsNoTracking()
            .Where(account => account.Kind == AccountKind.SystemClearing && account.Currency == currency)
            .Select(account => (Guid?)account.Id)
            .FirstOrDefaultAsync(cancellationToken);

        return id ?? throw new InvalidOperationException($"Clearing account for {currency.Code} is missing.");
    }
}