using Microsoft.EntityFrameworkCore;
using WalletLedger.Domain;
using WalletLedger.Infrastructure.Persistence;

namespace WalletLedger.Infrastructure.Accounts;

internal static class AccountLocking
{
    public static async Task<IReadOnlyDictionary<Guid, Account>> LockAsync(
        this WalletDbContext dbContext, IEnumerable<Guid> accountIds, CancellationToken cancellationToken)
    {
        var accounts = new List<Account>();

        foreach (var id in accountIds.Distinct())
        {
            var rows = await dbContext.Accounts
                .FromSql($"""SELECT * FROM "Accounts" WHERE "Id" = {id} FOR NO KEY UPDATE""")
                .ToListAsync(cancellationToken);

            accounts.Add(rows.Single());
        }

        return accounts.ToDictionary(account => account.Id);
    }
}