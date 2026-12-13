using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WalletLedger.Domain;
using WalletLedger.Infrastructure.Persistence;

namespace WalletLedger.Api.IntegrationTests.Infrastructure;

public static class SystemAccounts
{
    public static async Task<long> HoldBalanceAsync(IServiceProvider services, Currency currency)
    {
        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<WalletDbContext>();

        return await dbContext.Accounts
            .AsNoTracking()
            .Where(account => account.Kind == AccountKind.SystemHold && account.Currency == currency)
            .Select(account => account.BalanceMinorUnits)
            .SingleAsync();
    }
}