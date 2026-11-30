using Microsoft.EntityFrameworkCore;
using WalletLedger.Domain;
using WalletLedger.Infrastructure.Persistence;

namespace WalletLedger.Infrastructure.Accounts;

internal static class AccountLocking
{
    public static async Task<IReadOnlyDictionary<Guid, Account>> LockAsync(
        this WalletDbContext dbContext, IEnumerable<Guid> accountIds, CancellationToken cancellationToken)
    {
        var ids = accountIds.Distinct().ToArray();

        var accounts = await dbContext.Accounts
            .FromSql($"""SELECT * FROM "Accounts" WHERE "Id" = ANY({ids}) ORDER BY "Id" FOR NO KEY UPDATE""")
            .ToListAsync(cancellationToken);

        return accounts.ToDictionary(account => account.Id);
    }
}